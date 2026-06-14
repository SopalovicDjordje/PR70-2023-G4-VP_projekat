using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.ServiceModel;
using Common;

namespace Server
{
    /// <summary>
    /// WCF service implementation.
    /// Validates incoming samples, writes them to disk via SessionWriter,
    /// enforces the monotone RowIndex constraint, raises progress/warning
    /// events (Zadatak 8) and runs the analytics checks (Zadaci 9 & 10).
    /// </summary>
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single)]
    public class PvService : IService
    {
        // Active sessions: sessionId -> state
        private readonly Dictionary<string, SessionState> _sessions
            = new Dictionary<string, SessionState>();

        private readonly object _lock = new object();

        /// <summary>
        /// Event publisher (Zadatak 8). Program.cs subscribes to this to log
        /// progress, completion and warnings to the console.
        /// </summary>
        public TransferEventPublisher Events { get; } = new TransferEventPublisher();

        // -- Thresholds read from App.config (Zadatak 8/9/10) -----------------
        private readonly double _overTempThreshold;
        private readonly double _voltageImbalancePct;
        private readonly int _powerFlatlineWindow;     // K
        private readonly double _powerFlatlineEpsilon; // epsilon
        private readonly double _powerSpikeThreshold;  // prag

        public PvService()
        {
            _overTempThreshold    = ReadDouble("OverTempThreshold", 65.0);
            _voltageImbalancePct  = ReadDouble("VoltageImbalancePct", 0.05);
            _powerFlatlineWindow  = ReadInt("PowerFlatlineWindow", 10);
            _powerFlatlineEpsilon = ReadDouble("PowerFlatlineEpsilon", 0.5);
            _powerSpikeThreshold  = ReadDouble("PowerSpikeThreshold", 500.0);
        }

        // === StartSession ====================================================

        public SessionResult StartSession(PvMeta meta)
        {
            try
            {
                if (meta == null)
                    throw new FaultException<ServiceFault>(new ServiceFault("PvMeta cannot be null."));

                if (string.IsNullOrWhiteSpace(meta.SessionId))
                    throw new FaultException<ServiceFault>(new ServiceFault("SessionId is required."));

                lock (_lock)
                {
                    if (_sessions.ContainsKey(meta.SessionId))
                        return SessionResult.Warn($"Session '{meta.SessionId}' already open.");

                    // Use the CSV file name (no extension) as the PlantId folder name
                    string plantId = Path.GetFileNameWithoutExtension(meta.FileName ?? "unknown");
                    var writer = new SessionWriter(plantId, DateTime.Today);

                    _sessions[meta.SessionId] = new SessionState
                    {
                        Writer = writer,
                        Meta = meta
                    };
                }

                Events.RaiseTransferStarted(new TransferStartedEventArgs(
                    meta.SessionId, meta.FileName, meta.TotalRows, meta.RowLimitN));

                return SessionResult.Ok($"Session '{meta.SessionId}' started.");
            }
            catch (FaultException<ServiceFault>) { throw; }
            catch (Exception ex) { throw new FaultException<ServiceFault>(new ServiceFault(ex.Message)); }
        }

        // === PushSample =======================================================

        public SessionResult PushSample(PvSample sample)
        {
            try
            {
                if (sample == null)
                    throw new FaultException<ServiceFault>(new ServiceFault("Sample cannot be null."));

                SessionState state;
                lock (_lock)
                {
                    if (!_sessions.TryGetValue(sample.SessionId ?? "", out state))
                        throw new FaultException<ServiceFault>(
                            new ServiceFault($"No open session '{sample.SessionId}'."));
                }

                // --- Validation (Zadatak 3) -------------------------------------

                // 1. Monotone RowIndex
                if (sample.RowIndex <= state.LastRowIndex)
                {
                    string reason = $"Non-monotone RowIndex: got {sample.RowIndex}, expected > {state.LastRowIndex}";
                    state.Writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    state.RejectedCount++;
                    RaiseProgress(state, sample, accepted: false);
                    return SessionResult.Warn(reason);
                }

                // 2. AcPwrt must be >= 0 when present
                if (sample.AcPwrt.HasValue && sample.AcPwrt.Value < 0)
                {
                    string reason = $"AcPwrt < 0 ({sample.AcPwrt.Value})";
                    state.Writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    state.RejectedCount++;
                    RaiseProgress(state, sample, accepted: false);
                    return SessionResult.Warn(reason);
                }

                // 3. Line/AC voltages must be > 0 when present (non-sentinel)
                if (!PositiveIfPresent(sample.Vl1to2) || !PositiveIfPresent(sample.Vl2to3) ||
                    !PositiveIfPresent(sample.Vl3to1) || !PositiveIfPresent(sample.AcVlt1))
                {
                    string reason = "Voltage value is 0 or negative (non-sentinel)";
                    state.Writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    state.RejectedCount++;
                    RaiseProgress(state, sample, accepted: false);
                    return SessionResult.Warn(reason);
                }

                // --- Accept the row ----------------------------------------------
                state.Writer.WriteRow(sample);
                state.LastRowIndex = sample.RowIndex;
                state.AcceptedCount++;

                // --- Zadatak 7/8: progress event ----------------------------------
                RaiseProgress(state, sample, accepted: true);

                // --- Zadaci 9 & 10: analytics --------------------------------------
                RunAnalytics(state, sample);

                return SessionResult.Ok($"Row {sample.RowIndex} accepted.");
            }
            catch (FaultException<ServiceFault>) { throw; }
            catch (Exception ex) { throw new FaultException<ServiceFault>(new ServiceFault(ex.Message)); }
        }

        // === EndSession ========================================================

        public SessionResult EndSession(string sessionId)
        {
            try
            {
                SessionState state;
                lock (_lock)
                {
                    if (!_sessions.TryGetValue(sessionId ?? "", out state))
                        return SessionResult.Warn($"No open session '{sessionId}'.");

                    state.Writer.Dispose(); // flush + close session.csv / rejects.csv
                    _sessions.Remove(sessionId);
                }

                Events.RaiseTransferCompleted(new TransferCompletedEventArgs(
                    sessionId, state.AcceptedCount, state.RejectedCount, state.Meta?.RowLimitN ?? 0));

                return SessionResult.Ok($"Session '{sessionId}' closed.");
            }
            catch (Exception ex) { throw new FaultException<ServiceFault>(new ServiceFault(ex.Message)); }
        }

        // === Analytics (Zadaci 9 & 10) =========================================

        /// <summary>
        /// Runs the production (flatline/spike) and consistency (voltage/temp)
        /// checks for one accepted sample, raising OnWarningRaised as needed.
        /// </summary>
        private void RunAnalytics(SessionState state, PvSample sample)
        {
            // --- Zadatak 9: Flatline / Spike on ACPWRT --------------------------
            if (sample.AcPwrt.HasValue)
            {
                if (state.LastAcPwrt.HasValue)
                {
                    double delta = sample.AcPwrt.Value - state.LastAcPwrt.Value;

                    // Spike / clipping: power jumped by more than the threshold
                    if (delta > _powerSpikeThreshold)
                    {
                        Events.RaiseWarning(new WarningRaisedEventArgs(
                            sample.SessionId, sample.RowIndex, WarningType.PowerSpike,
                            $"ACPWRT poraslo za {delta:F2}W (prag {_powerSpikeThreshold:F2}W), " +
                            $"{state.LastAcPwrt.Value:F2} -> {sample.AcPwrt.Value:F2}"));
                    }

                    // Flatline / stall: power barely changing for K consecutive rows
                    if (Math.Abs(delta) < _powerFlatlineEpsilon)
                    {
                        state.FlatlineCount++;
                        if (state.FlatlineCount >= _powerFlatlineWindow && !state.FlatlineWarningActive)
                        {
                            state.FlatlineWarningActive = true;
                            Events.RaiseWarning(new WarningRaisedEventArgs(
                                sample.SessionId, sample.RowIndex, WarningType.PowerFlatline,
                                $"ACPWRT se nije promenilo (|delta|<{_powerFlatlineEpsilon}) " +
                                $"tokom {state.FlatlineCount} uzastopnih redova (vrednost ~{sample.AcPwrt.Value:F2}W)"));
                        }
                    }
                    else
                    {
                        state.FlatlineCount = 0;
                        state.FlatlineWarningActive = false;
                    }
                }

                state.LastAcPwrt = sample.AcPwrt;
            }

            // --- Zadatak 10a: Voltage imbalance ---------------------------------
            if (sample.Vl1to2.HasValue && sample.Vl2to3.HasValue && sample.Vl3to1.HasValue)
            {
                double max = Math.Max(sample.Vl1to2.Value, Math.Max(sample.Vl2to3.Value, sample.Vl3to1.Value));
                double min = Math.Min(sample.Vl1to2.Value, Math.Min(sample.Vl2to3.Value, sample.Vl3to1.Value));
                double range = max - min;
                double avg = (sample.Vl1to2.Value + sample.Vl2to3.Value + sample.Vl3to1.Value) / 3.0;

                if (avg > 0 && range > _voltageImbalancePct * avg)
                {
                    Events.RaiseWarning(new WarningRaisedEventArgs(
                        sample.SessionId, sample.RowIndex, WarningType.VoltageImbalance,
                        $"Raspon linijskih napona R={range:F2}V > {_voltageImbalancePct:P0} " +
                        $"od proseka ({avg:F2}V) [VL1TO2={sample.Vl1to2:F1}, VL2TO3={sample.Vl2to3:F1}, VL3TO1={sample.Vl3to1:F1}]"));
                }
            }

            // --- Zadatak 10b: Over-temperature -----------------------------------
            if (sample.Temper.HasValue && sample.Temper.Value > _overTempThreshold)
            {
                Events.RaiseWarning(new WarningRaisedEventArgs(
                    sample.SessionId, sample.RowIndex, WarningType.OverTemperature,
                    $"TEMPER={sample.Temper.Value:F1}C > prag {_overTempThreshold:F1}C"));
            }
        }

        // === Helpers ============================================================

        private void RaiseProgress(SessionState state, PvSample sample, bool accepted)
        {
            int received = state.AcceptedCount + state.RejectedCount;
            Events.RaiseSampleReceived(new SampleReceivedEventArgs(
                sample.SessionId, sample.RowIndex, received, state.Meta.RowLimitN, accepted));
        }

        private static bool PositiveIfPresent(double? v) =>
            !v.HasValue || v.Value > 0;

        private static double ReadDouble(string key, double fallback)
        {
            string raw = ConfigurationManager.AppSettings[key];
            return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : fallback;
        }

        private static int ReadInt(string key, int fallback)
        {
            string raw = ConfigurationManager.AppSettings[key];
            return int.TryParse(raw, out int v) ? v : fallback;
        }
    }
}

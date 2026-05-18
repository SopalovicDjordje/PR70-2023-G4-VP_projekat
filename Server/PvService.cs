using System;
using System.Collections.Generic;
using System.ServiceModel;
using Common;

namespace Server
{
 
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single)]
    public class PvService : IService
    {
        private readonly Dictionary<string, (SessionWriter Writer, int LastRowIndex)> _sessions
            = new Dictionary<string, (SessionWriter, int)>();

        private readonly object _lock = new object();

        // ── StartSession ───────────────────────────────────────────────────

        public SessionResult StartSession(PvMeta meta)
        {
            try
            {
                if (meta == null)
                    throw new FaultException<ServiceFault>(
                        new ServiceFault("PvMeta cannot be null."));

                if (string.IsNullOrWhiteSpace(meta.SessionId))
                    throw new FaultException<ServiceFault>(
                        new ServiceFault("SessionId is required."));

                lock (_lock)
                {
                    if (_sessions.ContainsKey(meta.SessionId))
                        return SessionResult.Warn($"Session '{meta.SessionId}' already open.");

                    // Use FileName (without extension) as the PlantId folder name
                    string plantId = System.IO.Path.GetFileNameWithoutExtension(meta.FileName ?? "unknown");
                    var writer = new SessionWriter(plantId, DateTime.Today);

                    _sessions[meta.SessionId] = (writer, -1);
                }

                Console.WriteLine($"[Server] Session started: {meta.SessionId}  file={meta.FileName}  limit={meta.RowLimitN}");
                return SessionResult.Ok($"Session '{meta.SessionId}' started.");
            }
            catch (FaultException<ServiceFault>)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new FaultException<ServiceFault>(new ServiceFault(ex.Message));
            }
        }

        // ── PushSample ─────────────────────────────────────────────────────

        public SessionResult PushSample(PvSample sample)
        {
            try
            {
                if (sample == null)
                    throw new FaultException<ServiceFault>(new ServiceFault("Sample cannot be null."));

                SessionWriter writer;
                int lastIndex;

                lock (_lock)
                {
                    if (!_sessions.TryGetValue(sample.SessionId ?? "", out var entry))
                        throw new FaultException<ServiceFault>(
                            new ServiceFault($"No open session '{sample.SessionId}'."));

                    writer = entry.Writer;
                    lastIndex = entry.LastRowIndex;
                }

                // ── Validation ──────────────────────────────────────────────

                // 1. Monotone RowIndex
                if (sample.RowIndex <= lastIndex)
                {
                    string reason = $"Non-monotone RowIndex: got {sample.RowIndex}, expected > {lastIndex}";
                    writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    return SessionResult.Warn(reason);
                }

                // 2. AcPwrt must be >= 0 when present
                if (sample.AcPwrt.HasValue && sample.AcPwrt.Value < 0)
                {
                    string reason = $"AcPwrt < 0 ({sample.AcPwrt.Value})";
                    writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    return SessionResult.Warn(reason);
                }

                // 3. Line voltages must be > 0 when present
                if (!PositiveIfPresent(sample.Vl1to2) ||
                    !PositiveIfPresent(sample.Vl2to3) ||
                    !PositiveIfPresent(sample.Vl3to1) ||
                    !PositiveIfPresent(sample.AcVlt1))
                {
                    string reason = "Voltage value is 0 or negative (non-sentinel)";
                    writer.WriteReject(sample.RowIndex, reason, $"Day={sample.Day} Hour={sample.Hour}");
                    return SessionResult.Warn(reason);
                }

                // ── Accept the row ──────────────────────────────────────────
                writer.WriteRow(sample);

                lock (_lock)
                {
                    if (_sessions.TryGetValue(sample.SessionId, out var entry))
                        _sessions[sample.SessionId] = (entry.Writer, sample.RowIndex);
                }

                Console.WriteLine($"[Server] Row {sample.RowIndex:D4}  Day={sample.Day}  Hour={sample.Hour}  AcPwrt={sample.AcPwrt}");
                return SessionResult.Ok($"Row {sample.RowIndex} accepted.");
            }
            catch (FaultException<ServiceFault>)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new FaultException<ServiceFault>(new ServiceFault(ex.Message));
            }
        }

        // ── EndSession ─────────────────────────────────────────────────────

        public SessionResult EndSession(string sessionId)
        {
            try
            {
                lock (_lock)
                {
                    if (!_sessions.TryGetValue(sessionId ?? "", out var entry))
                        return SessionResult.Warn($"No open session '{sessionId}'.");

                    entry.Writer.Dispose();          // flush + close files
                    _sessions.Remove(sessionId);
                }

                Console.WriteLine($"[Server] Session ended: {sessionId}");
                return SessionResult.Ok($"Session '{sessionId}' closed.");
            }
            catch (Exception ex)
            {
                throw new FaultException<ServiceFault>(new ServiceFault(ex.Message));
            }
        }

        // ── Helpers ────────────────────────────────────────────────────────

        private static bool PositiveIfPresent(double? v) =>
            !v.HasValue || v.Value > 0;
    }
}

using System;

namespace Server
{
    /// <summary>
    /// Types of warnings raised by the analytics checks (Zadaci 9 & 10).
    /// </summary>
    public enum WarningType
    {
        PowerFlatline,
        PowerSpike,
        VoltageImbalance,
        OverTemperature
    }

    /// <summary>
    /// Raised once, in StartSession, when a new transfer begins.
    /// </summary>
    public class TransferStartedEventArgs : EventArgs
    {
        public string SessionId { get; }
        public string FileName { get; }
        public int TotalRows { get; }
        public int RowLimitN { get; }

        public TransferStartedEventArgs(string sessionId, string fileName, int totalRows, int rowLimitN)
        {
            SessionId = sessionId;
            FileName = fileName;
            TotalRows = totalRows;
            RowLimitN = rowLimitN;
        }
    }

    /// <summary>
    /// Raised after every PushSample (accepted or rejected) with progress info.
    /// </summary>
    public class SampleReceivedEventArgs : EventArgs
    {
        public string SessionId { get; }
        public int RowIndex { get; }
        public int ReceivedCount { get; }
        public int RowLimitN { get; }
        public bool Accepted { get; }
        public double PercentComplete { get; }

        public SampleReceivedEventArgs(string sessionId, int rowIndex, int receivedCount, int rowLimitN, bool accepted)
        {
            SessionId = sessionId;
            RowIndex = rowIndex;
            ReceivedCount = receivedCount;
            RowLimitN = rowLimitN;
            Accepted = accepted;
            PercentComplete = rowLimitN > 0 ? (double)receivedCount / rowLimitN * 100.0 : 0.0;
        }
    }

    /// <summary>
    /// Raised once, in EndSession, when the transfer is complete.
    /// </summary>
    public class TransferCompletedEventArgs : EventArgs
    {
        public string SessionId { get; }
        public int AcceptedCount { get; }
        public int RejectedCount { get; }
        public int RowLimitN { get; }

        public TransferCompletedEventArgs(string sessionId, int acceptedCount, int rejectedCount, int rowLimitN)
        {
            SessionId = sessionId;
            AcceptedCount = acceptedCount;
            RejectedCount = rejectedCount;
            RowLimitN = rowLimitN;
        }
    }

    /// <summary>
    /// Raised whenever an analytics threshold (Zadaci 9 & 10) is crossed.
    /// </summary>
    public class WarningRaisedEventArgs : EventArgs
    {
        public string SessionId { get; }
        public int RowIndex { get; }
        public WarningType WarningType { get; }
        public string Message { get; }

        public WarningRaisedEventArgs(string sessionId, int rowIndex, WarningType warningType, string message)
        {
            SessionId = sessionId;
            RowIndex = rowIndex;
            WarningType = warningType;
            Message = message;
        }
    }

    /// <summary>
    /// Publisher class implementing the publish-subscribe pattern (Vezbe 6/7).
    /// PvService raises these events; subscribers (e.g. the console logger in
    /// Program.cs) react without PvService needing to know about them.
    ///
    /// Events follow the Microsoft-recommended pattern:
    ///   public delegate void XHandler(object sender, XEventArgs e);
    ///   public event XHandler OnX;
    /// </summary>
    public class TransferEventPublisher
    {
        public delegate void TransferStartedHandler(object sender, TransferStartedEventArgs e);
        public event TransferStartedHandler OnTransferStarted;

        public delegate void SampleReceivedHandler(object sender, SampleReceivedEventArgs e);
        public event SampleReceivedHandler OnSampleReceived;

        public delegate void TransferCompletedHandler(object sender, TransferCompletedEventArgs e);
        public event TransferCompletedHandler OnTransferCompleted;

        public delegate void WarningRaisedHandler(object sender, WarningRaisedEventArgs e);
        public event WarningRaisedHandler OnWarningRaised;

        public void RaiseTransferStarted(TransferStartedEventArgs e) => OnTransferStarted?.Invoke(this, e);
        public void RaiseSampleReceived(SampleReceivedEventArgs e) => OnSampleReceived?.Invoke(this, e);
        public void RaiseTransferCompleted(TransferCompletedEventArgs e) => OnTransferCompleted?.Invoke(this, e);
        public void RaiseWarning(WarningRaisedEventArgs e) => OnWarningRaised?.Invoke(this, e);
    }
}

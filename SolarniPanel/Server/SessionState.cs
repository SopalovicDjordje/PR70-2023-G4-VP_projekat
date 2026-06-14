using Common;

namespace Server
{
    /// <summary>
    /// Per-session bookkeeping kept by PvService while a session is open.
    /// Held in a Dictionary&lt;sessionId, SessionState&gt; on the singleton service.
    /// </summary>
    internal class SessionState
    {
        public SessionWriter Writer { get; set; }
        public PvMeta Meta { get; set; }

        /// <summary>Last accepted RowIndex (-1 = none yet). Used to enforce monotone RowIndex.</summary>
        public int LastRowIndex { get; set; } = -1;

        public int AcceptedCount { get; set; } = 0;
        public int RejectedCount { get; set; } = 0;

        // --- Zadatak 9: flatline / spike tracking on ACPWRT -----------------
        public double? LastAcPwrt { get; set; } = null;
        public int FlatlineCount { get; set; } = 0;
        public bool FlatlineWarningActive { get; set; } = false;
    }
}

using System.Runtime.Serialization;

namespace Common
{
    /// <summary>
    /// One measurement sample from the solar-panel CSV.
    /// Nullable doubles are used for sentinel / missing values (32767.0 -> null).
    /// </summary>
    [DataContract]
    public class PvSample
    {
        /// <summary>Session this sample belongs to.</summary>
        [DataMember]
        public string SessionId { get; set; }

        /// <summary>0-based row index inside the sent batch (must be monotonically increasing).</summary>
        [DataMember]
        public int RowIndex { get; set; }

        /// <summary>DAY - integer date stamp (e.g. 2023335).</summary>
        [DataMember]
        public int Day { get; set; }

        /// <summary>HOUR - time-of-day string (e.g. "0:05:00").</summary>
        [DataMember]
        public string Hour { get; set; }

        /// <summary>ACPWRT - AC Power total (W). Null when sentinel.</summary>
        [DataMember]
        public double? AcPwrt { get; set; }

        /// <summary>DCVOLT - DC Voltage (V). Null when sentinel.</summary>
        [DataMember]
        public double? DcVolt { get; set; }

        /// <summary>TEMPER - Device/module temperature (C). Null when sentinel.</summary>
        [DataMember]
        public double? Temper { get; set; }

        /// <summary>VL1TO2 - Line voltage L1-L2 (V). Null when sentinel.</summary>
        [DataMember]
        public double? Vl1to2 { get; set; }

        /// <summary>VL2TO3 - Line voltage L2-L3 (V). Null when sentinel.</summary>
        [DataMember]
        public double? Vl2to3 { get; set; }

        /// <summary>VL3TO1 - Line voltage L3-L1 (V). Null when sentinel.</summary>
        [DataMember]
        public double? Vl3to1 { get; set; }

        /// <summary>ACCUR1 - AC current phase 1 (A). Null when sentinel.</summary>
        [DataMember]
        public double? AcCur1 { get; set; }

        /// <summary>ACVLT1 - AC voltage phase 1 (V). Null when sentinel.</summary>
        [DataMember]
        public double? AcVlt1 { get; set; }
    }
}

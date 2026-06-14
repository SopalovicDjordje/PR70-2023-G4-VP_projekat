using System.Runtime.Serialization;

namespace Common
{
    /// <summary>
    /// Metadata sent by the client at the start of a session.
    /// </summary>
    [DataContract]
    public class PvMeta
    {
        [DataMember]
        public string SessionId { get; set; }

        /// <summary>Original CSV file name (without path).</summary>
        [DataMember]
        public string FileName { get; set; }

        /// <summary>Total rows available in the CSV (before the N-row limit).</summary>
        [DataMember]
        public int TotalRows { get; set; }

        /// <summary>Schema / format version string, e.g. "1.0".</summary>
        [DataMember]
        public string SchemaVersion { get; set; }

        /// <summary>How many rows the client will actually send (the N-row limit).</summary>
        [DataMember]
        public int RowLimitN { get; set; }
    }
}

using System.Runtime.Serialization;

namespace Common
{
    public enum ResultType
    {
        Success,
        Warning,
        Failed
    }


    [DataContract]
    public class SessionResult
    {
        [DataMember]
        public ResultType ResultType { get; set; }

        [DataMember]
        public string Message { get; set; }

        // ── Factory helpers ────────────────────────────────────────────────

        public static SessionResult Ok(string msg = "OK") =>
            new SessionResult { ResultType = ResultType.Success, Message = msg };

        public static SessionResult Warn(string msg) =>
            new SessionResult { ResultType = ResultType.Warning, Message = msg };

        public static SessionResult Fail(string msg) =>
            new SessionResult { ResultType = ResultType.Failed, Message = msg };
    }


    [DataContract]
    public class ServiceFault
    {
        public ServiceFault() { }

        public ServiceFault(string message)
        {
            Message = message;
        }

        [DataMember]
        public string Message { get; set; }
    }
}

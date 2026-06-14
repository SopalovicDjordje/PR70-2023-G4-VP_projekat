using System.Runtime.Serialization;

namespace Common
{
    public enum ResultType
    {
        Success,
        Warning,
        Failed
    }

    /// <summary>
    /// Generic response returned by every service method.
    /// </summary>
    [DataContract]
    public class SessionResult
    {
        [DataMember]
        public ResultType ResultType { get; set; }

        [DataMember]
        public string Message { get; set; }

        public static SessionResult Ok(string msg = "OK") =>
            new SessionResult { ResultType = ResultType.Success, Message = msg };

        public static SessionResult Warn(string msg) =>
            new SessionResult { ResultType = ResultType.Warning, Message = msg };

        public static SessionResult Fail(string msg) =>
            new SessionResult { ResultType = ResultType.Failed, Message = msg };
    }

    /// <summary>
    /// Fault detail transmitted over WCF when an exception occurs.
    /// </summary>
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

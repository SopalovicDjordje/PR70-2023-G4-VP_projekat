using System.ServiceModel;

namespace Common
{
    [ServiceContract]
    public interface IService
    {
        [OperationContract]
        [FaultContract(typeof(ServiceFault))]
        SessionResult StartSession(PvMeta meta);

        [OperationContract]
        [FaultContract(typeof(ServiceFault))]
        SessionResult PushSample(PvSample sample);

        [OperationContract]
        [FaultContract(typeof(ServiceFault))]
        SessionResult EndSession(string sessionId);
    }
}

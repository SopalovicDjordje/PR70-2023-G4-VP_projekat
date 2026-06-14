using System;
using System.ServiceModel;
using Common;

namespace Client
{
    /// <summary>
    /// Thin wrapper around ChannelFactory&lt;IService&gt;.
    /// Implements IDisposable so the channel is always closed properly,
    /// even if the caller crashes mid-transfer.
    /// </summary>
    public class WcfProxy : IDisposable
    {
        private ChannelFactory<IService> _factory;
        private IService _channel;
        private bool _disposed = false;

        public WcfProxy()
        {
            // "PvServiceEndpoint" must match the endpoint name in Client App.config
            _factory = new ChannelFactory<IService>("PvServiceEndpoint");
            _channel = _factory.CreateChannel();
        }

        // -- Forwarded service calls ---------------------------------------------

        public SessionResult StartSession(PvMeta meta) =>
            _channel.StartSession(meta);

        public SessionResult PushSample(PvSample sample) =>
            _channel.PushSample(sample);

        public SessionResult EndSession(string sessionId) =>
            _channel.EndSession(sessionId);

        // -- Dispose pattern --------------------------------------------------------

        ~WcfProxy() => Dispose(false);

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    try
                    {
                        if (_factory?.State == CommunicationState.Opened)
                            _factory.Close();
                        else
                            _factory?.Abort();
                    }
                    catch
                    {
                        _factory?.Abort();
                    }
                }
                _disposed = true;
            }
        }
    }
}

using System;
using System.ServiceModel;

namespace Server
{
    class Program
    {
        static void Main(string[] args)
        {
            ServiceHost host = null;
            try
            {
                host = new ServiceHost(typeof(PvService));
                host.Open();

                Console.WriteLine("=== Solarni Panel – Server ===");
                Console.WriteLine("Service is running. Press ENTER to stop.");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Server ERROR] {ex.Message}");
            }
            finally
            {
                try { host?.Close(); }
                catch { host?.Abort(); }
            }
        }
    }
}

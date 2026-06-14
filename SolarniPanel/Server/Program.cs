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
                // Create the singleton service instance ourselves so we can
                // subscribe to its events (Zadatak 8) before WCF starts
                // dispatching calls to it.
                var serviceInstance = new PvService();
                SubscribeToEvents(serviceInstance.Events);

                host = new ServiceHost(serviceInstance);
                host.Open();

                Console.WriteLine("=== Solarni Panel - Server ===");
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

        /// <summary>
        /// Subscribers (Zadatak 8): log/GUI messages.
        /// This console output also satisfies Zadatak 7's requirement to show
        /// "prenos u toku..." / "prenos zavrsen" with a counter and percentage.
        /// </summary>
        private static void SubscribeToEvents(TransferEventPublisher events)
        {
            events.OnTransferStarted += (sender, e) =>
            {
                Console.WriteLine();
                Console.WriteLine($"[Server] === Sesija {e.SessionId} pokrenuta ===");
                Console.WriteLine($"[Server] Fajl: {e.FileName}  Ukupno redova u CSV: {e.TotalRows}  Limit (N): {e.RowLimitN}");
                Console.WriteLine("[Server] Prenos u toku...");
            };

            events.OnSampleReceived += (sender, e) =>
            {
                string status = e.Accepted ? "OK  " : "WARN";
                Console.WriteLine(
                    $"[Server] Prenos u toku... red {e.RowIndex,4} [{status}]  " +
                    $"({e.ReceivedCount}/{e.RowLimitN}, {e.PercentComplete:F1}%)");
            };

            events.OnWarningRaised += (sender, e) =>
            {
                Console.WriteLine($"[Server] !! UPOZORENJE [{e.WarningType}] red {e.RowIndex}: {e.Message}");
            };

            events.OnTransferCompleted += (sender, e) =>
            {
                Console.WriteLine("[Server] Prenos zavrsen.");
                Console.WriteLine($"[Server] Prihvaceno: {e.AcceptedCount}  Odbijeno: {e.RejectedCount}  (od ukupno {e.RowLimitN})");
                Console.WriteLine($"[Server] === Sesija {e.SessionId} zatvorena ===");
                Console.WriteLine();
            };
        }
    }
}

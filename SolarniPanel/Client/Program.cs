using System;
using System.Configuration;
using System.IO;
using Common;

namespace Client
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Solarni Panel - Client ===");

            // -- Read configuration -------------------------------------------------
            string csvPath     = ConfigurationManager.AppSettings["csvPath"];
            string rowLimitStr = ConfigurationManager.AppSettings["rowLimitN"];

            if (!File.Exists(csvPath))
            {
                Console.WriteLine($"[Client ERROR] CSV file not found: {csvPath}");
                Console.WriteLine("Press ENTER to exit.");
                Console.ReadLine();
                return;
            }

            if (!int.TryParse(rowLimitStr, out int rowLimit) || rowLimit <= 0)
                rowLimit = 100;

            string sessionId = Guid.NewGuid().ToString("N");

            // -- Open CSV parser (IDisposable) ---------------------------------------
            using (var parser = new CsvParser(csvPath, rowLimit))
            {
                int totalRows = parser.CountTotalRows();
                Console.WriteLine($"[Client] CSV total rows : {totalRows}");
                Console.WriteLine($"[Client] Row limit (N)  : {rowLimit}");
                Console.WriteLine($"[Client] Session ID     : {sessionId}");
                Console.WriteLine();

                var meta = new PvMeta
                {
                    SessionId     = sessionId,
                    FileName      = Path.GetFileName(csvPath),
                    TotalRows     = totalRows,
                    SchemaVersion = "1.0",
                    RowLimitN     = rowLimit
                };

                // -- Open WCF proxy (IDisposable) -------------------------------------
                using (var proxy = new WcfProxy())
                {
                    try
                    {
                        // 1. StartSession
                        var startResult = proxy.StartSession(meta);
                        Console.WriteLine($"[Client] StartSession -> {startResult.ResultType}: {startResult.Message}");

                        if (startResult.ResultType == ResultType.Failed)
                        {
                            Console.WriteLine("[Client] Aborting - server rejected session start.");
                            return;
                        }

                        // 2. PushSample - sequential streaming: one row, wait for
                        //    the server's confirmation (SessionResult), then the
                        //    next row. This loop blocks on each call, so the next
                        //    PushSample is only sent after the previous one has
                        //    been acknowledged by the server (Zadatak 7).
                        int sent     = 0;
                        int rejected = 0;

                        foreach (var sample in parser.ReadSamples(sessionId))
                        {
                            var pushResult = proxy.PushSample(sample);

                            string status;
                            if (pushResult.ResultType == ResultType.Success)
                                status = "OK  ";
                            else if (pushResult.ResultType == ResultType.Warning)
                                status = "WARN";
                            else
                                status = "FAIL";

                            Console.WriteLine($"[Client] Row {sample.RowIndex,4} -> {status} : {pushResult.Message}");

                            if (pushResult.ResultType == ResultType.Success)
                                sent++;
                            else
                                rejected++;
                        }

                        Console.WriteLine();
                        Console.WriteLine($"[Client] Transfer complete. Sent: {sent}  Rejected: {rejected}");

                        // 3. EndSession
                        var endResult = proxy.EndSession(sessionId);
                        Console.WriteLine($"[Client] EndSession -> {endResult.ResultType}: {endResult.Message}");
                    }
                    catch (System.ServiceModel.FaultException<ServiceFault> fex)
                    {
                        Console.WriteLine($"[Client] Service fault: {fex.Detail?.Message}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Client ERROR] {ex.Message}");
                    }
                }   // WcfProxy.Dispose() called here -> channel closed
            }       // CsvParser.Dispose() called here -> files closed

            Console.WriteLine("\nPress ENTER to exit.");
            Console.ReadLine();
        }
    }
}

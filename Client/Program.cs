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
            Console.WriteLine("=== Solarni Panel – Client ===");

            // ── Read configuration ─────────────────────────────────────────
            string csvPath  = ConfigurationManager.AppSettings["csvPath"];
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

            // ── Open CSV parser (IDisposable) ──────────────────────────────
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

                // ── Open WCF proxy (IDisposable) ───────────────────────────
                using (var proxy = new WcfProxy())
                {
                    try
                    {
                        var startResult = proxy.StartSession(meta);
                        Console.WriteLine($"[Client] StartSession → {startResult.ResultType}: {startResult.Message}");

                        if (startResult.ResultType == ResultType.Failed)
                        {
                            Console.WriteLine("[Client] Aborting – server rejected session start.");
                            return;
                        }
                        
                        int sent     = 0;
                        int rejected = 0;

                        foreach (var sample in parser.ReadSamples(sessionId))
                        {
                            var pushResult = proxy.PushSample(sample);

                            if (pushResult.ResultType == ResultType.Failed)
                            {
                                Console.WriteLine($"[Client] Row {sample.RowIndex} FAILED: {pushResult.Message}");
                                rejected++;
                            }
                            else if (pushResult.ResultType == ResultType.Warning)
                            {
                                Console.WriteLine($"[Client] Row {sample.RowIndex} WARNING: {pushResult.Message}");
                                rejected++;
                            }
                            else
                            {
                                sent++;
                            }
 
                            if ((sent + rejected) % 10 == 0)
                            {
                                int done = sent + rejected;
                                int pct  = rowLimit > 0 ? done * 100 / rowLimit : 0;
                                Console.WriteLine($"[Client] Transfer in progress... {done}/{rowLimit} ({pct}%)");
                            }
                        }

                        Console.WriteLine();
                        Console.WriteLine($"[Client] Transfer complete. Sent: {sent}  Rejected: {rejected}");                        
                        var endResult = proxy.EndSession(sessionId);
                        Console.WriteLine($"[Client] EndSession → {endResult.ResultType}: {endResult.Message}");
                    }
                    catch (System.ServiceModel.FaultException<ServiceFault> fex)
                    {
                        Console.WriteLine($"[Client] Service fault: {fex.Detail?.Message}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Client ERROR] {ex.Message}");
                    }
                }  
            }       
            Console.WriteLine("\nPress ENTER to exit.");
            Console.ReadLine();
        }
    }
}

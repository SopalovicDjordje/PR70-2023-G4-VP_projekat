using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Common;

namespace Client
{
    /// <summary>
    /// Reads the solar-panel CSV (comma-separated) and yields PvSample objects.
    ///
    /// Column positions are detected from the header row by name, so the parser
    /// is immune to leading empty columns or reordered columns.
    ///
    /// Sentinel value 32767.0  -> null.
    /// Bad rows are written to rejected_client.csv and skipped.
    /// Implements IDisposable (Dispose pattern) over StreamReader / FileStream.
    /// </summary>
    public class CsvParser : IDisposable
    {
        private const double Sentinel = 32767.0;

        // Column names as they appear in the header row (case-insensitive).
        private const string HdrDay    = "DAY";
        private const string HdrHour   = "HOUR";
        private const string HdrAcPwrt = "ACPWRT";
        private const string HdrDcVolt = "DCVOLT";
        private const string HdrTemper = "TEMPER";
        private const string HdrVl1to2 = "VL1TO2";
        private const string HdrVl2to3 = "VL2TO3";
        private const string HdrVl3to1 = "VL3TO1";
        private const string HdrAcCur1 = "ACCUR1";
        private const string HdrAcVlt1 = "ACVLT1";

        // Resolved indices (set when the header row is parsed).
        private int _colDay    = -1;
        private int _colHour   = -1;
        private int _colAcPwrt = -1;
        private int _colDcVolt = -1;
        private int _colTemper = -1;
        private int _colVl1to2 = -1;
        private int _colVl2to3 = -1;
        private int _colVl3to1 = -1;
        private int _colAcCur1 = -1;
        private int _colAcVlt1 = -1;

        private readonly string _csvPath;
        private readonly int    _rowLimit;

        private FileStream   _csvFs;
        private StreamReader _reader;

        private FileStream   _rejectFs;
        private StreamWriter _rejectWriter;

        private bool _headerParsed = false;
        private bool _disposed     = false;

        public CsvParser(string csvPath, int rowLimit, string rejectPath = "rejected_client.csv")
        {
            _csvPath  = csvPath;
            _rowLimit = rowLimit;

            _csvFs  = new FileStream(csvPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            _reader = new StreamReader(_csvFs, Encoding.UTF8);

            _rejectFs     = new FileStream(rejectPath, FileMode.Append, FileAccess.Write, FileShare.Read);
            _rejectWriter = new StreamWriter(_rejectFs, Encoding.UTF8);

            if (_rejectFs.Length == 0)
                _rejectWriter.WriteLine("RowIndex,Reason,RawLine");

            ParseHeader();
        }

        // -- Public API ---------------------------------------------------------

        public IEnumerable<PvSample> ReadSamples(string sessionId)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CsvParser));
            if (!_headerParsed)
                throw new InvalidOperationException("Header could not be parsed.");

            int rowIndex = 0;
            string line;

            while ((line = _reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (rowIndex >= _rowLimit) break;

                string[] cols = line.Split(',');

                if (!int.TryParse(GetCol(cols, _colDay), out int day))
                {
                    LogReject(rowIndex, "Unparsable DAY", line);
                    continue;
                }

                string hour = GetCol(cols, _colHour);
                if (string.IsNullOrWhiteSpace(hour))
                {
                    LogReject(rowIndex, "Missing HOUR", line);
                    continue;
                }

                double? acPwrt = ParseChannel(cols, _colAcPwrt);
                double? dcVolt = ParseChannel(cols, _colDcVolt);
                double? temper = ParseChannel(cols, _colTemper);
                double? vl1to2 = ParseChannel(cols, _colVl1to2);
                double? vl2to3 = ParseChannel(cols, _colVl2to3);
                double? vl3to1 = ParseChannel(cols, _colVl3to1);
                double? acCur1 = ParseChannel(cols, _colAcCur1);
                double? acVlt1 = ParseChannel(cols, _colAcVlt1);

                if (GetColRaw(cols, _colAcPwrt)?.Trim() == "32767")
                    Console.WriteLine($"[Parser] Row {rowIndex}: ACPWRT was sentinel (32767) - sent as null.");

                yield return new PvSample
                {
                    SessionId = sessionId,
                    RowIndex  = rowIndex++,
                    Day       = day,
                    Hour      = hour,
                    AcPwrt    = acPwrt,
                    DcVolt    = dcVolt,
                    Temper    = temper,
                    Vl1to2    = vl1to2,
                    Vl2to3    = vl2to3,
                    Vl3to1    = vl3to1,
                    AcCur1    = acCur1,
                    AcVlt1    = acVlt1
                };
            }
        }

        public int CountTotalRows()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CsvParser));

            _csvFs.Seek(0, SeekOrigin.Begin);
            _reader.DiscardBufferedData();

            int count = 0;
            bool skippedHeader = false;
            string line;

            while ((line = _reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (!skippedHeader) { skippedHeader = true; continue; }
                count++;
            }

            RewindToData();
            return count;
        }

        // -- Dispose pattern ------------------------------------------------------

        ~CsvParser() => Dispose(false);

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
                    _rejectWriter?.Flush();
                    _rejectWriter?.Close();
                    _rejectFs?.Close();

                    _reader?.Close();
                    _csvFs?.Close();
                }
                _disposed = true;
            }
        }

        // -- Private helpers --------------------------------------------------------

        private void ParseHeader()
        {
            string headerLine = null;
            while ((headerLine = _reader.ReadLine()) != null)
                if (!string.IsNullOrWhiteSpace(headerLine)) break;

            if (headerLine == null)
                throw new InvalidOperationException("CSV file is empty.");

            string[] headers = headerLine.Split(',');

            for (int i = 0; i < headers.Length; i++)
            {
                switch (headers[i].Trim().ToUpperInvariant())
                {
                    case HdrDay:    _colDay    = i; break;
                    case HdrHour:   _colHour   = i; break;
                    case HdrAcPwrt: _colAcPwrt = i; break;
                    case HdrDcVolt: _colDcVolt = i; break;
                    case HdrTemper: _colTemper = i; break;
                    case HdrVl1to2: _colVl1to2 = i; break;
                    case HdrVl2to3: _colVl2to3 = i; break;
                    case HdrVl3to1: _colVl3to1 = i; break;
                    case HdrAcCur1: _colAcCur1 = i; break;
                    case HdrAcVlt1: _colAcVlt1 = i; break;
                }
            }

            Console.WriteLine("[Parser] Header resolved:");
            Console.WriteLine($"  DAY={_colDay}  HOUR={_colHour}  ACPWRT={_colAcPwrt}  DCVOLT={_colDcVolt}  TEMPER={_colTemper}");
            Console.WriteLine($"  VL1TO2={_colVl1to2}  VL2TO3={_colVl2to3}  VL3TO1={_colVl3to1}  ACCUR1={_colAcCur1}  ACVLT1={_colAcVlt1}");

            if (_colDay < 0 || _colHour < 0)
                throw new InvalidOperationException(
                    "DAY or HOUR column not found. Check the file is comma-separated and header names match.");

            _headerParsed = true;
        }

        private void RewindToData()
        {
            _csvFs.Seek(0, SeekOrigin.Begin);
            _reader.DiscardBufferedData();
            _reader.ReadLine(); // skip header
        }

        private static double? ParseChannel(string[] cols, int index)
        {
            if (index < 0) return null;
            string raw = GetCol(cols, index);
            if (string.IsNullOrWhiteSpace(raw)) return null;
            if (!double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                return null;
            return Math.Abs(val - Sentinel) < 0.001 ? (double?)null : val;
        }

        private static string GetCol(string[] cols, int index) =>
            index >= 0 && index < cols.Length ? cols[index].Trim() : null;

        private static string GetColRaw(string[] cols, int index) =>
            index >= 0 && index < cols.Length ? cols[index] : null;

        private void LogReject(int rowIndex, string reason, string rawLine)
        {
            _rejectWriter?.WriteLine($"{rowIndex},{reason},{rawLine?.Replace(",", ";")}");
            Console.WriteLine($"[Parser] Rejected row {rowIndex}: {reason}");
        }
    }
}

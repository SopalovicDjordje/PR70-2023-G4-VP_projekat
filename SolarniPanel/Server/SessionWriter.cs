using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Server
{
    /// <summary>
    /// Opens/creates two CSV files for a session:
    ///   Data/{PlantId}/{YYYY-MM-DD}/session.csv   - valid rows
    ///   Data/{PlantId}/{YYYY-MM-DD}/rejects.csv   - invalid rows with reason
    ///
    /// Implements IDisposable (Dispose pattern) to guarantee flush + close
    /// even if the caller crashes mid-transfer.
    /// </summary>
    public class SessionWriter : IDisposable
    {
        private readonly string _sessionPath;
        private FileStream _sessionFs;
        private StreamWriter _sessionWriter;

        private FileStream _rejectFs;
        private StreamWriter _rejectWriter;

        private bool _disposed = false;

        public string SessionDirectory => _sessionPath;

        public SessionWriter(string plantId, DateTime sessionDate)
        {
            // Build  Data/<PlantId>/<YYYY-MM-DD>/
            _sessionPath = Path.Combine(
                "Data",
                plantId,
                sessionDate.ToString("yyyy-MM-dd"));

            Directory.CreateDirectory(_sessionPath);

            // -- session.csv --------------------------------------------------
            string sessionFile = Path.Combine(_sessionPath, "session.csv");
            _sessionFs = new FileStream(
                sessionFile,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read);
            _sessionWriter = new StreamWriter(_sessionFs, Encoding.UTF8);

            // Write header if the file is new (empty)
            if (_sessionFs.Length == 0)
                _sessionWriter.WriteLine(
                    "RowIndex,Day,Hour,AcPwrt,DcVolt,Temper," +
                    "Vl1to2,Vl2to3,Vl3to1,AcCur1,AcVlt1");

            // -- rejects.csv ---------------------------------------------------
            string rejectFile = Path.Combine(_sessionPath, "rejects.csv");
            _rejectFs = new FileStream(
                rejectFile,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read);
            _rejectWriter = new StreamWriter(_rejectFs, Encoding.UTF8);

            if (_rejectFs.Length == 0)
                _rejectWriter.WriteLine("RowIndex,Reason,RawInput");
        }

        // -- Public write methods ----------------------------------------------

        public void WriteRow(Common.PvSample s)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SessionWriter));

            _sessionWriter.WriteLine(
                $"{s.RowIndex}," +
                $"{s.Day}," +
                $"{s.Hour}," +
                $"{Fmt(s.AcPwrt)}," +
                $"{Fmt(s.DcVolt)}," +
                $"{Fmt(s.Temper)}," +
                $"{Fmt(s.Vl1to2)}," +
                $"{Fmt(s.Vl2to3)}," +
                $"{Fmt(s.Vl3to1)}," +
                $"{Fmt(s.AcCur1)}," +
                $"{Fmt(s.AcVlt1)}");
        }

        public void WriteReject(int rowIndex, string reason, string raw)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SessionWriter));
            string safeRaw = raw?.Replace(",", ";") ?? "";
            _rejectWriter.WriteLine($"{rowIndex},{reason},{safeRaw}");
        }

        // -- Dispose pattern ----------------------------------------------------

        ~SessionWriter()
        {
            Dispose(false);
        }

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
                    _sessionWriter?.Flush();
                    _sessionWriter?.Close();
                    _sessionFs?.Close();

                    _rejectWriter?.Flush();
                    _rejectWriter?.Close();
                    _rejectFs?.Close();
                }
                _disposed = true;
            }
        }

        // -- Helpers --------------------------------------------------------

        private static string Fmt(double? v) =>
            v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "";
    }
}

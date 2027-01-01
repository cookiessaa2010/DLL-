using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace KaiCleave
{
    // One consumer owns both files. Producers never wait for disk I/O.
    internal sealed class LogWriter
    {
        private readonly BlockingCollection<string> _lines =
            new BlockingCollection<string>(new ConcurrentQueue<string>(), 2048);
        private readonly string _path;
        private readonly Thread _thread;
        private readonly int _limit;
        private int _dropped;
        private volatile string _error;

        internal int Dropped => Volatile.Read(ref _dropped);
        internal string Error => _error;
        internal bool Running => _thread.IsAlive;
        internal bool Stopping => _lines.IsAddingCompleted;

        internal LogWriter(string path, int limit = 2 * 1024 * 1024)
        {
            _path = path;
            _limit = limit;
            _thread = new Thread(Run) { IsBackground = true, Name = "KaiCleave.AsyncLogger" };
            _thread.Start();
        }

        internal void Write(string line)
        {
            try
            {
                if (line.Length > 2048) line = line.Substring(0, 2048);
                if (!_lines.TryAdd(line)) Interlocked.Increment(ref _dropped);
            }
            catch (InvalidOperationException) { Interlocked.Increment(ref _dropped); }
        }

        internal bool Stop()
        {
            _lines.CompleteAdding();
            return _thread.Join(1500);
        }

        private void Run()
        {
            var batch = new StringBuilder(8192);
            var utf8 = new UTF8Encoding(false);
            while (!_lines.IsCompleted)
            {
                if (!_lines.TryTake(out string first, 250)) continue;
                batch.Clear();
                batch.AppendLine(first);
                int count = 1;
                while (batch.Length < 8192 && _lines.TryTake(out string next))
                {
                    batch.AppendLine(next);
                    count++;
                }
                try
                {
                    string text = batch.ToString();
                    var file = new FileInfo(_path);
                    if (file.Exists && file.Length + utf8.GetByteCount(text) > _limit)
                    {
                        string backup = _path + ".1";
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(_path, backup);
                    }
                    File.AppendAllText(_path, text, utf8);
                }
                catch (Exception ex)
                {
                    _error = ex.GetType().Name;
                    Interlocked.Add(ref _dropped, count);
                    Thread.Sleep(100);
                }
            }
        }
    }
}

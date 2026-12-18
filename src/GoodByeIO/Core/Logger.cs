using System;
using System.Collections.Generic;
using System.IO;

namespace GoodByeIO.Core
{
    public class LogEntry
    {
        public DateTime Time;
        public string Level;
        public string Message;
    }

    public class Logger
    {
        readonly object _lock = new object();
        readonly List<LogEntry> _entries = new List<LogEntry>();
        bool _fileWarned;

        public Logger(string filePath) { FilePath = filePath; }

        public string FilePath { get; private set; }
        public event Action<LogEntry> Entry;

        public IReadOnlyList<LogEntry> Entries
        {
            get { lock (_lock) return _entries.ToArray(); }
        }

        public void Info(string m) { Add("INFO", m); }
        public void Warn(string m) { Add("WARN", m); }
        public void Error(string m) { Add("ERROR", m); }

        public void Clear() { lock (_lock) _entries.Clear(); }

        void Add(string level, string message)
        {
            var e = new LogEntry { Time = DateTime.Now, Level = level, Message = message };
            lock (_lock)
            {
                _entries.Add(e);
                try
                {
                    var dir = Path.GetDirectoryName(FilePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.AppendAllText(FilePath, e.Time.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    if (!_fileWarned)
                    {
                        _fileWarned = true;
                        _entries.Add(new LogEntry { Time = DateTime.Now, Level = "WARN", Message = "Could not write the log file:" + ex.Message });
                    }
                }
            }
            var h = Entry; if (h != null) h(e);
        }
    }
}

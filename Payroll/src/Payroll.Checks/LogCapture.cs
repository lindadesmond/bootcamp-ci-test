using Microsoft.Extensions.Logging;

namespace Payroll.Checks;

// One log record as the app wrote it: the text, and the separate values of
// its message template and scopes.
public sealed record LogRecord(string Category, LogLevel Level, int EventId,
    string Message, Dictionary<string, object?> Values,
    Dictionary<string, object?> ScopeValues)
{
    // Everything a log file would show, for searching
    public string Text => $"{Message} " +
        string.Join(' ', Values.Values.Concat(ScopeValues.Values));
}

// A logging provider that keeps every record in memory, so the checks can
// read what the app logged. Logging is an interface too: a test can plug in
// its own provider, as a test double replaces any other service.
public sealed class LogCapture : ILoggerProvider, ISupportExternalScope
{
    private readonly List<LogRecord> _records = [];
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public List<LogRecord> Records
    {
        get
        {
            lock (_records)
            {
                return [.. _records];
            }
        }
    }

    public ILogger CreateLogger(string categoryName) =>
        new CapturingLogger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) =>
        _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private void Add(LogRecord record)
    {
        lock (_records)
        {
            _records.Add(record);
        }
    }

    private sealed class CapturingLogger : ILogger
    {
        private readonly LogCapture _owner;
        private readonly string _category;

        public CapturingLogger(LogCapture owner, string category)
        {
            _owner = owner;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => _owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId,
            TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Dictionary<string, object?> values = Pairs(state);
            Dictionary<string, object?> scopeValues = [];
            _owner._scopes.ForEachScope((scope, into) =>
            {
                foreach ((string key, object? value) in Pairs(scope))
                {
                    into[key] = value;
                }
            }, scopeValues);
            _owner.Add(new LogRecord(_category, logLevel, eventId.Id,
                formatter(state, exception), values, scopeValues));
        }

        private static Dictionary<string, object?> Pairs(object? state) =>
            state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.Where(p => p.Key != "{OriginalFormat}")
                    .GroupBy(p => p.Key)
                    .ToDictionary(g => g.Key, g => g.Last().Value)
                : [];
    }
}

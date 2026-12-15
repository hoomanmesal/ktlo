namespace Ktlo.Engine;

/// <summary>Turns typed text into an <see cref="Intent"/>, or a hint for anything it does not accept. Never throws.</summary>
public static class CommandParser
{
    public const int MaxLength = 200;

    const string EmptyHint = "Type `help` to see what you can run.";
    const string TooLongHint = "Command too long.";
    const string TailLog = "/var/log/api.log";

    const string HelpUsage = "usage: help";
    const string StatusUsage = "usage: status";
    const string DfUsage = "usage: df [-h]";
    const string DuUsage = "usage: du -sh /var/log/*";
    const string TopUsage = "usage: top";
    const string TailUsage = "usage: tail [-f] [-n <lines>] /var/log/api.log";
    const string SelectUsage = "usage: select * from pg_stat_activity; or select pg_terminate_backend(<pid>);";
    const string LogRotateUsage = "usage: logrotate [-f /etc/logrotate.conf]";
    const string LogLevelUsage = "usage: loglevel <service> <info|debug>";
    const string RestartUsage = "usage: restart <service>";
    const string ScaleUsage = "usage: scale <service> <count>";

    public static ParseResult Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Hint(EmptyHint);
        if (text.Length > MaxLength) return Hint(TooLongHint);

        var lower = text.Trim().ToLowerInvariant();
        var words = lower.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        switch (words[0])
        {
            case "help":
                return words.Length == 1 ? Ok(IntentKind.Help, District.Overview, true) : Hint(HelpUsage);

            case "status":
                return words.Length == 1 ? Ok(IntentKind.Status, District.Overview, true) : Hint(StatusUsage);

            case "df":
                return words.Length == 1 || (words.Length == 2 && words[1] == "-h")
                    ? Ok(IntentKind.DiskFree, District.Data, true)
                    : Hint(DfUsage);

            case "du":
                return (words.Length == 2 && words[1] == "/var/log")
                    || (words.Length == 3 && words[1] == "-sh" && (words[2] == "/var/log" || words[2] == "/var/log/*"))
                    ? Ok(IntentKind.DiskUsage, District.Data, true)
                    : Hint(DuUsage);

            case "top":
                return words.Length == 1 ? Ok(IntentKind.Top, District.App, true) : Hint(TopUsage);

            case "tail":
                return ParseTail(words);

            case "select":
                return ParseSelect(lower);

            case "logrotate":
                return words.Length == 1 || (words.Length == 3 && words[1] == "-f" && words[2] == "/etc/logrotate.conf")
                    ? Ok(IntentKind.LogRotate, District.Data, false)
                    : Hint(LogRotateUsage);

            case "loglevel":
                if (words.Length != 3) return Hint(LogLevelUsage);
                if (UnknownService(words[1]) is { } badLevelSvc) return badLevelSvc;
                return words[2] switch
                {
                    "info" => Ok(IntentKind.SetLogLevel, District.App, false, words[1], level: LogLevel.Info),
                    "debug" => Ok(IntentKind.SetLogLevel, District.App, false, words[1], level: LogLevel.Debug),
                    _ => Hint(LogLevelUsage),
                };

            case "restart":
                if (words.Length != 2) return Hint(RestartUsage);
                return UnknownService(words[1]) ?? Ok(IntentKind.Restart, District.App, false, words[1]);

            case "scale":
                if (words.Length != 3) return Hint(ScaleUsage);
                if (UnknownService(words[1]) is { } badScaleSvc) return badScaleSvc;
                return TryParseNumber(words[2], allowSign: true, out var count)
                    ? Ok(IntentKind.Scale, District.App, false, words[1], count)
                    : Hint(ScaleUsage);

            default:
                return Hint($"command not found: {Printable(words[0], 20)}. Type `help`.");
        }
    }

    static ParseResult ParseTail(string[] words)
    {
        int? lines = null;
        int i = 1;
        while (i < words.Length - 1)
        {
            if (words[i] == "-f") i++;
            else if (words[i] == "-n" && i + 1 < words.Length - 1 && TryParseNumber(words[i + 1], allowSign: false, out var n))
            {
                lines = n;
                i += 2;
            }
            else return Hint(TailUsage);
        }
        return i == words.Length - 1 && words[i] == TailLog
            ? Ok(IntentKind.TailLog, District.App, true, number: lines)
            : Hint(TailUsage);
    }

    static ParseResult ParseSelect(string lower)
    {
        var sql = lower.EndsWith(';') ? lower[..^1].TrimEnd() : lower;
        var words = sql.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length >= 4 && words[^2] == "from" && words[^1] == "pg_stat_activity")
            return Ok(IntentKind.DbActivity, District.Data, true);

        var call = string.Concat(words.AsSpan(1));
        const string prefix = "pg_terminate_backend(";
        if (call.StartsWith(prefix, StringComparison.Ordinal) && call.EndsWith(')')
            && TryParseNumber(call[prefix.Length..^1], allowSign: false, out var pid))
            return Ok(IntentKind.DbTerminate, District.Data, false, number: pid);

        return Hint(SelectUsage);
    }

    static ParseResult? UnknownService(string service) =>
        service == "api" ? null : Hint($"unknown service `{Printable(service, 20)}`. Services: api");

    /// <summary>ASCII digits only, at most 9 of them, with an optional leading '-' when allowed.</summary>
    static bool TryParseNumber(string s, bool allowSign, out int value)
    {
        value = 0;
        var negative = allowSign && s.StartsWith('-');
        var digits = negative ? s[1..] : s;
        if (digits.Length == 0 || digits.Length > 9) return false;
        foreach (var c in digits)
        {
            if (c < '0' || c > '9') return false;
            value = value * 10 + (c - '0');
        }
        if (negative) value = -value;
        return true;
    }

    /// <summary>Cuts to <paramref name="max"/> characters and replaces control characters with '?', so hints never echo terminal escapes.</summary>
    static string Printable(string s, int max)
    {
        var cut = s.Length > max ? s[..max] : s;
        var chars = cut.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (char.IsControl(chars[i])) chars[i] = '?';
        return new string(chars);
    }

    static ParseResult Ok(IntentKind kind, District district, bool readsOnly, string? service = null, int? number = null, LogLevel? level = null) =>
        new(new Intent(kind, district, readsOnly, service, number, level), null);

    static ParseResult Hint(string hint) => new(null, hint);
}

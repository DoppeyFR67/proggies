using System.Text.Json;

namespace Proggies;

/// <summary>Lets another plugin (FFMCP) read reports and change spots. Takes and returns JSON.</summary>
public static class Remote
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    private sealed class Request
    {
        public int Back { get; set; }
        public string? Name { get; set; }
        public string? Spot { get; set; }
        public string? Job { get; set; }
        public string? Loop { get; set; }
        public string? Panto { get; set; }
        public FailBoard? Replace { get; set; }
    }

    public static string Call(string what, string json)
    {
        object result;
        try
        {
            var request = JsonSerializer.Deserialize<Request>(string.IsNullOrWhiteSpace(json) ? "{}" : json, Options) ?? new();
            result = what switch { "report" => Report(request), "spots" => Spots(request), "fails" => Fails(request), _ => throw new ArgumentException($"unknown call '{what}'") };
        }
        catch (Exception e) when (e is ArgumentException or JsonException) { result = new { error = e.Message }; }
        return JsonSerializer.Serialize(result, Options);
    }

    private static object Report(Request request)
    {
        var pulls = PullRecorder.Pulls;
        if (request.Back < 0 || request.Back >= pulls.Count) throw new ArgumentException($"{pulls.Count} pulls recorded");
        var p = pulls[^(request.Back + 1)];
        var r = PullRecorder.Report(p);
        return new
        {
            start = p.Start.ToString("yyyy-MM-dd HH:mm:ss"), seconds = Math.Round(p.Length), chat = new[] { r.Headline, r.Advice }, r.FirstDeath,
            cause = r.Cause == null ? null : new { sure = r.Cause.Sure.ToString(), r.Cause.Text },
            mistakes = r.Mistakes.Select(m => new { t = Math.Round(m.T, 1), sure = m.Sure.ToString(), m.Text }),
            you = r.Mine, yourProgramLoopJob = r.MyJob, deaths = r.Deaths, mits = r.Mits, file = PullRecorder.PathOf(p),
        };
    }

    private static object Spots(Request request)
    {
        var config = Plugin.Config;
        if (request.Name is { Length: > 0 } name)
        {
            var spot = request.Spot?.ToUpperInvariant();
            if (spot is not (null or "" or "AUTO") && !PullAnalyzer.Spots.Contains(spot)) throw new ArgumentException($"'spot' must be AUTO or one of {string.Join(", ", PullAnalyzer.Spots)}");
            var party = Plugin.Party();
            var player = party.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? new RaidPlayer(0, name, request.Job ?? "");
            config.SetSpot(player, spot is null or "" or "AUTO" ? null : spot, party);
        }
        foreach (var order in new[] { request.Loop, request.Panto })
            if (order != null && !PullAnalyzer.IsOrder(order)) throw new ArgumentException("an order is the letters M, T, R and H, for example MTRH");
        if (request.Loop != null) config.LoopOrder = request.Loop.ToUpperInvariant();
        if (request.Panto != null) config.PantoOrder = request.Panto.ToUpperInvariant();
        config.Save();
        PullRecorder.Refresh();
        return new
        {
            loopOrder = config.LoopOrder, pantoOrder = config.PantoOrder, saved = config.Spots,
            party = PullAnalyzer.Assign(Plugin.Party(), config.SpotsFor(Plugin.Party())).Select(a => new { a.Player.Name, a.Player.Job, a.Spot, a.Guessed }),
        };
    }

    private static object Fails(Request request)
    {
        var config = Plugin.Config;
        if (request.Replace is { } board)
        {
            config.FailsTonight = board;
            config.FailsEver = JsonSerializer.Deserialize<FailBoard>(JsonSerializer.Serialize(board))!; // a copy, they count separately
            config.LastPull = DateTime.UtcNow;
            config.Save();
        }
        static object Show(FailBoard b) => new { b.Pulls, players = b.Rows().Select(r => new { r.Name, r.Total, mistakes = r.Kinds.Select(k => $"{k.Label} {k.Times}x") }) };
        return new { tonight = Show(config.FailsTonight), ever = Show(config.FailsEver) };
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using GW2RaidStats.Infrastructure.Services;
using GW2RaidStats.Server.Services;

namespace GW2RaidStats.Server.Controllers;

[ApiController]
[Route("api/recap")]
public class RecapController : ControllerBase
{
    private readonly RecapService _recapService;
    private readonly SettingsService _settingsService;
    private readonly IOptions<JsonOptions> _jsonOptions;

    public RecapController(RecapService recapService, SettingsService settingsService, IOptions<JsonOptions> jsonOptions)
    {
        _recapService = recapService;
        _settingsService = settingsService;
        _jsonOptions = jsonOptions;
    }

    /// <summary>
    /// Whether the current year's recap has been published early
    /// </summary>
    [HttpGet("publish")]
    public async Task<ActionResult<RecapPublishStatus>> GetPublishStatus(CancellationToken ct)
    {
        var currentYear = DateTime.UtcNow.Year;
        var published = await _settingsService.GetRecapPublishedYearAsync(ct);
        return Ok(new RecapPublishStatus(currentYear, published == currentYear));
    }

    /// <summary>
    /// Publish or unpublish the current year's recap
    /// </summary>
    [HttpPut("publish")]
    public async Task<ActionResult> SetPublishStatus([FromBody] SetRecapPublishRequest request, CancellationToken ct)
    {
        await _settingsService.SetRecapPublishedYearAsync(request.Published ? DateTime.UtcNow.Year : null, ct);
        return NoContent();
    }

    /// <summary>
    /// Accounts left out of one year's recap
    /// </summary>
    [HttpGet("excluded/{year:int}")]
    public async Task<ActionResult<List<string>>> GetExcludedAccounts(int year, CancellationToken ct)
    {
        var accounts = await _settingsService.GetRecapExcludedAccountsAsync(year, ct);
        return Ok(accounts.OrderBy(a => a, StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>
    /// Set the accounts left out of one year's recap
    /// </summary>
    [HttpPut("excluded/{year:int}")]
    public async Task<ActionResult> SetExcludedAccounts(int year, [FromBody] List<string> accounts, CancellationToken ct)
    {
        await _settingsService.SetRecapExcludedAccountsAsync(year, accounts, ct);
        return NoContent();
    }

    /// <summary>
    /// Guild members in a year's recap, with their gamer names
    /// </summary>
    [HttpGet("gamer-names/{year:int}")]
    public async Task<ActionResult<List<RecapGamerName>>> GetGamerNames(int year, CancellationToken ct)
    {
        return Ok(await _recapService.GetGamerNamesAsync(year, ct));
    }

    /// <summary>
    /// Set gamer names (blank clears one)
    /// </summary>
    [HttpPut("gamer-names")]
    public async Task<ActionResult> SetGamerNames([FromBody] List<RecapGamerName> names, CancellationToken ct)
    {
        await _recapService.SetGamerNamesAsync(names, ct);
        return NoContent();
    }

    /// <summary>
    /// Narration for a year's recap: slide key -> clip URL and the line it speaks (for subtitles).
    /// Empty when the year has no narration.
    /// </summary>
    [HttpGet("narration/{year:int}")]
    public async Task<ActionResult<Dictionary<string, NarrationClip>>> GetNarration(
        int year, [FromServices] RecapNarrationService narration, CancellationToken ct)
    {
        return Ok(await narration.GetClipsAsync(year, ct));
    }

    /// <summary>
    /// One narration clip. File names include a hash of the text, so they can be cached forever.
    /// </summary>
    [HttpGet("narration/{year:int}/audio/{fileName}")]
    public ActionResult GetNarrationAudio(int year, string fileName, [FromServices] RecapNarrationService narration)
    {
        var path = narration.GetAudioPath(year, fileName);
        if (path == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        var contentType = path.EndsWith(".m4a", StringComparison.OrdinalIgnoreCase) ? "audio/mp4" : "audio/mpeg";
        return PhysicalFile(path, contentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// Admin: whether narration can be generated, and how far the current run has got
    /// </summary>
    [HttpGet("narration/{year:int}/status")]
    public async Task<ActionResult<NarrationStatus>> GetNarrationStatus(
        int year, [FromServices] RecapNarrationService narration, [FromServices] RecapNarrationJob job, CancellationToken ct)
    {
        var script = await narration.GetScriptAsync(year, ct);
        var clips = await narration.GetClipsAsync(year, ct);
        var run = job.Current?.Year == year ? job.Current : null;
        string[] errors;
        lock (run?.Errors ?? new List<string>()) errors = run?.Errors.ToArray() ?? [];
        return Ok(new NarrationStatus(
            narration.IsConfigured,
            script?.Lines.Count ?? 0,
            clips.Count,
            run?.Running ?? false,
            run?.Total ?? 0,
            run?.Generated ?? 0,
            run?.Reused ?? 0,
            errors,
            run?.Failure,
            script?.Lines.Where(l => l.Note != null).Select(l => $"{l.Key}: {l.Note}").ToList() ?? new()));
    }

    /// <summary>
    /// Admin: (re)generate the year's narration in the background. Only changed lines cost credits.
    /// </summary>
    [HttpPost("narration/{year:int}/generate")]
    public ActionResult GenerateNarration(int year, [FromServices] RecapNarrationService narration, [FromServices] RecapNarrationJob job)
    {
        if (!narration.IsConfigured) return BadRequest("ElevenLabs is not configured: set ELEVENLABS_API_KEY.");
        return job.TryStart(year) ? Accepted() : Conflict("Narration is already being generated.");
    }

    /// <summary>
    /// Get available years for recap
    /// </summary>
    [HttpGet("years")]
    public async Task<ActionResult<List<int>>> GetAvailableYears(CancellationToken ct)
    {
        var years = await _recapService.GetAvailableYearsAsync(ct);
        return Ok(years);
    }

    /// <summary>
    /// Get yearly recap data
    /// </summary>
    [HttpGet("{year}")]
    public async Task<ActionResult<YearlyRecap>> GetYearlyRecap(int year, CancellationToken ct)
    {
        // Same JSON settings as every other endpoint, with gamer names swapped in
        var json = await _recapService.GetYearlyRecapJsonAsync(year, _jsonOptions.Value.JsonSerializerOptions, ct);
        return Content(json, "application/json");
    }
}

public record NarrationStatus(
    bool Configured,
    int ScriptLines,
    int Clips,
    bool Running,
    int Total,
    int Generated,
    int Reused,
    string[] Errors,
    string? Failure,
    List<string> Notes);

public record RecapPublishStatus(int CurrentYear, bool Published);
public record SetRecapPublishRequest(bool Published);

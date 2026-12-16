using Microsoft.AspNetCore.Mvc;
using GW2RaidStats.Infrastructure.Services;

namespace GW2RaidStats.Server.Controllers;

[ApiController]
[Route("api/recap")]
public class RecapController : ControllerBase
{
    private readonly RecapService _recapService;
    private readonly SettingsService _settingsService;

    public RecapController(RecapService recapService, SettingsService settingsService)
    {
        _recapService = recapService;
        _settingsService = settingsService;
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
        var recap = await _recapService.GetYearlyRecapAsync(year, ct);
        return Ok(recap);
    }
}

public record RecapPublishStatus(int CurrentYear, bool Published);
public record SetRecapPublishRequest(bool Published);

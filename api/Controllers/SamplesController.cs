using Microsoft.AspNetCore.Mvc;
using TalentMatch.Api.Models;
using TalentMatch.Api.Services;

namespace TalentMatch.Api.Controllers;

// Made-up demo data. Resumes are added one per request so the UI can show progress.
[ApiController]
[Route("api/samples")]
public class SamplesController(CandidateIngestionService ingestion, IConfiguration config, IWebHostEnvironment env) : ControllerBase
{
    private string Folder => Path.Combine(env.ContentRootPath, config["Samples:Path"] ?? "../samples");

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var jobFile = Path.Combine(Folder, "job-description.txt");
        if (!System.IO.File.Exists(jobFile)) return NotFound("The samples folder is missing.");

        // First line is the title, the rest is the description.
        var parts = (await System.IO.File.ReadAllTextAsync(jobFile, ct)).Split('\n', 2);
        return Ok(new SampleSet(parts[0].Trim(), parts.ElementAtOrDefault(1)?.Trim() ?? "", ResumeNames()));
    }

    [HttpPost("{name}")]
    public async Task<IActionResult> Add(string name, CancellationToken ct)
    {
        // Matching against the listing, not building a path from input, rules out traversal.
        if (!ResumeNames().Contains(name)) return NotFound();

        await using var stream = System.IO.File.OpenRead(Path.Combine(Folder, "resumes", name));
        try
        {
            return Ok(await ingestion.IngestAsync(name, stream, ct));
        }
        catch (ResumeRejectedException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private List<string> ResumeNames()
    {
        var folder = Path.Combine(Folder, "resumes");
        return Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.pdf").Select(p => Path.GetFileName(p)!).Order().ToList()
            : [];
    }
}

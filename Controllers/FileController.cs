using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

[Authorize]
public class FileController : Controller
{
    private const long MaxBytes = 10 * 1024 * 1024; // 10 MB
    private static readonly HashSet<string> AllowedExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".txt", ".csv", ".zip", ".png", ".jpg", ".jpeg", ".gif", ".webp",
        ".webm", ".mp3", ".ogg", ".wav", ".m4a"
    };

    private readonly IWebHostEnvironment _env;
    private readonly ILogger<FileController> _logger;

    public FileController(IWebHostEnvironment env, ILogger<FileController> logger)
    {
        _env = env;
        _logger = logger;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxBytes)]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "No file provided." });
        if (file.Length > MaxBytes)
            return BadRequest(new { error = "File exceeds 10 MB limit." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedExt.Contains(ext))
            return BadRequest(new { error = "File type not allowed." });

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var safeName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadsDir, safeName);
        await using (var stream = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(stream);
        }

        var displayName = Path.GetFileName(file.FileName);
        var isImage = ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp";
        var isAudio = ext is ".webm" or ".mp3" or ".ogg" or ".wav" or ".m4a";
        return Ok(new
        {
            url = $"/uploads/{safeName}",
            name = displayName,
            type = isImage ? "image" : isAudio ? "voice" : "file"
        });
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace Edu_Infinite.Api.Controllers.Course
{
   [Route("api/video")]
   [ApiController]
   public class VideoStreamController : ControllerBase
   {
      private readonly string _videoFolder;
      public VideoStreamController(IWebHostEnvironment env)
      {
         _videoFolder = Path.Combine(env.ContentRootPath, "wwwroot", "videos");
      }

      [HttpGet("stream/{fileName}")]
      public IActionResult GetVideo(string fileName)
      {
         var filePath = Path.Combine(_videoFolder, fileName);

         if (!System.IO.File.Exists(filePath))
            return NotFound();

			var provider = new FileExtensionContentTypeProvider();
			provider.Mappings[".mkv"] = "video/x-matroska"; // add mkv if needed

			if (!provider.TryGetContentType(filePath, out var contentType))
				contentType = "video/mp4"; // fallback

			var stream = System.IO.File.OpenRead(filePath);
         return File(stream, contentType, enableRangeProcessing: true);
      }
   }
}

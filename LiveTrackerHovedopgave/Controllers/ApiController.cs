using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace LiveTrackerHovedopgave.Controllers;

// Skrevet med "Attribute" til sidst, så den ikke forveksles med klassen ApiController
[ApiControllerAttribute]
[Route("api/progress")]
public class ApiController : ControllerBase
{
    private readonly IBundleRepository bundleRepository;

    public ApiController(IBundleRepository bundleRepository)
    {
        this.bundleRepository = bundleRepository;
    }

    // GET api/progress/{saveFolderName}
    [HttpGet("{saveFolderName}")]
    public ActionResult<List<GoldenScroll>> Get(string saveFolderName)
    {
        return bundleRepository.GetAll(saveFolderName);
    }

    // POST api/progress/{saveFolderName}
    [HttpPost("{saveFolderName}")]
    public IActionResult Post(string saveFolderName, List<GoldenScroll> rooms)
    {
        try
        {
            bool saved = bundleRepository.SaveProgress(saveFolderName, rooms);

            if (saved)
            {
                return Ok();
            }

            return NotFound("Saven findes ikke i databasen");
        }
        catch (SqlException exception) when (exception.Number == 50001)
        {
            // 50001 er vores egen THROW i SaveProgress (ukendt slot)
            return BadRequest(exception.Message);
        }
    }
}
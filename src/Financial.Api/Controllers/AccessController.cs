using Financial.Api.Access;
using Financial.Api.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

[ApiController]
[Route("access")]
public sealed class AccessController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(AccessDTO), StatusCodes.Status200OK)]
    public ActionResult<AccessDTO> GetAccess()
    {
        var person = SignedInPerson.Of(HttpContext);

        return Ok(new AccessDTO
        {
            Email = person.Email,
            Role = AccessRoleNames.NameOf(person.Role),
            CanSave = person.CanSave,
            ReadOnlyReason = person.ReadOnlyReason
        });
    }
}

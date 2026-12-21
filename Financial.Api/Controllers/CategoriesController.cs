using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Controllers;

/// <summary>
/// Manages transaction categories.
/// </summary>
[ApiController]
[Route("categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
    }

    /// <summary>Lists all categories, active and inactive, in tree order: each category is followed by its
    /// sub-categories, and categories that share a parent are sorted by name.</summary>
    /// <remarks>A sub-category reports its top-level category's IsInvestment and IsTithe. Active is the category's
    /// own value; IsEffectivelyActive is true only while it and every category above it are active.</remarks>
    /// <returns>200 OK with the full list of categories.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDTO>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<CategoryDTO>> GetCategories()
    {
        var result = _categoryService.GetCategories();
        return Ok(result);
    }

    /// <summary>Creates a new category, top-level or under a parent category.</summary>
    /// <param name="request">The category's name, Active/IsInvestment/IsTithe flags and optional ParentId. The flags
    /// are ignored when ParentId is set: a sub-category takes its top-level category's flags.</param>
    /// <returns>200 OK with the created category, 400 Bad Request if the request is invalid or the parent is not
    /// found, or 409 Conflict if a category with the same name already sits under the same parent.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(CategoryDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDTO>> CreateCategory([FromBody] CategoryCreateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var category = await _categoryService.CreateCategoryAsync(request);
        return Ok(category);
    }

    /// <summary>Updates a category's name, Active/IsInvestment/IsTithe flags and parent.</summary>
    /// <param name="id">The category's identifier.</param>
    /// <param name="request">The new field values. A ParentId different from the current one moves the category;
    /// null or missing makes it top-level. The flags are ignored when ParentId is set.</param>
    /// <returns>200 OK with the updated category; 400 Bad Request if the request is invalid, the parent is not
    /// found, is the category itself or one of its sub-categories, or the move would change whether its expenses
    /// count as investment or tithe; 404 Not Found if no such category exists; or 409 Conflict if a category with
    /// the same name already sits under the same parent.</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(CategoryDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDTO>> UpdateCategory(Guid id, [FromBody] CategoryUpdateDTO? request)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var category = await _categoryService.UpdateCategoryAsync(id, request);
        return Ok(category);
    }

    /// <summary>Deletes a category. A sub-category in use is deleted by moving what it holds to its parent.</summary>
    /// <param name="id">The category's identifier.</param>
    /// <param name="moveToParent">True to move the sub-category's expenses and its own sub-categories to its parent
    /// in the same save; false or missing deletes it only when it has neither. Ignored for a top-level category.</param>
    /// <returns>200 OK if deleted; 404 Not Found if no such category exists; or 409 Conflict if it is a Pots account's
    /// category, a top-level category with expenses or sub-categories, a sub-category in use without moveToParent, or
    /// one whose sub-categories share a name with a sub-category of its parent.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteCategory(Guid id, [FromQuery] bool moveToParent = false)
    {
        await _categoryService.DeleteCategoryAsync(id, moveToParent);
        return Ok();
    }
}

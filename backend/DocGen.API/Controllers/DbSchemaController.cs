using DocGen.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocGen.API.Controllers;

[Authorize]
[ApiController]
[Route("api/db-schema")]
public class DbSchemaController(IDbSchemaService schemaService, IConfiguration config) : ControllerBase
{
    [HttpGet("primary-table")]
    public IActionResult GetPrimaryTable() =>
        Ok(new { tableName = config["DocGen:PrimaryDataTable"] ?? "employees" });

    [HttpGet("tables")]
    public async Task<IActionResult> GetTables() =>
        Ok(await schemaService.GetTablesAsync());

    [HttpGet("tables/{tableName}/columns")]
    public async Task<IActionResult> GetColumns(string tableName) =>
        Ok(await schemaService.GetColumnsAsync(tableName));

    [HttpGet("tables/{tableName}/rows")]
    public async Task<IActionResult> GetRows(string tableName) =>
        Ok(await schemaService.GetRowsAsync(tableName));

    [HttpGet("tables/{tableName}/rows/{pkValue}")]
    public async Task<IActionResult> GetRowValues(string tableName, string pkValue)
    {
        var values = await schemaService.GetRowValuesAsync(tableName, pkValue);
        return values.Count == 0 ? NotFound() : Ok(values);
    }
}

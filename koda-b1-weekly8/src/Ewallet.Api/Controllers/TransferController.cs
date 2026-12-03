using Ewallet.Application.Common;
using Ewallet.Application.DTOs;
using Ewallet.Application.Services;
using KodaStore.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ewallet.Api.Controllers;

[ApiController]
[Route("api/transfer")]
[Authorize(Policy = AppPolicies.CanManageWallet)]
public sealed class TransferController : ControllerBase
{
    private readonly ITransferService _service;
    private readonly ILogger<TransferController> _logger;

    public TransferController(ITransferService service, ILogger<TransferController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpPost]
    [ProducesResponseType(typeof(TransactionsTransferResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Transfer([FromBody] TransferRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.TransferAsync(request, cancellationToken);
            if (!result.IsSuccess)
            {
                return result.Error!.Type switch
                {
                    ResultErrorType.NotFound => Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Data tidak ditemukan",
                        detail: result.Error.Message
                    ),

                    ResultErrorType.Conflict => Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Transfer gagal",
                        detail: result.Error.Message
                    ),

                    _ => Problem(statusCode: StatusCodes.Status500InternalServerError)
                };
            }
            // if (result is null)
            // {
            //     return Problem(
            //         statusCode: StatusCodes.Status404NotFound,
            //         title: "Wallet tidak ditemukan",
            //         detail: "Wallet pengirim atau penerima tidak ditemukan."
            //     );
            // }
            return Ok(new
            {
                message = "Transfer berhasil",
                data = result
            });
        }
        catch (ArgumentException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Transfer gagal",
                detail: ex.Message
            );
        }
        catch (KeyNotFoundException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Wallet tidak ditemukan",
                detail: ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Tidak dapat transfer ke diri sendiri",
                detail: ex.Message);
        }
    }
}


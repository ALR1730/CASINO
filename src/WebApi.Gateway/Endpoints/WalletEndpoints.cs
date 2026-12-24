using Core.Contracts.V1;
using Finance.Ledger.Application;
using Finance.Ledger.Domain;

namespace WebApi.Gateway.Endpoints;

internal static class WalletEndpoints
{
    public static IEndpointRouteBuilder MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder wallet = app.MapGroup("/api/v1/wallet").RequireAuthorization();

        wallet.MapGet("/balances", async (
            System.Security.Claims.ClaimsPrincipal principal,
            WalletQueryService queryService,
            HttpContext context,
            CancellationToken ct) =>
        {
            if (!TryResolveUserId(principal, out Guid userId))
            {
                return ToUnauthorized(context);
            }

            WalletBalancesSnapshot snapshot = await queryService.GetBalancesAsync(userId, ct);
            return Results.Ok(new WalletBalancesResponse(
                snapshot.UserId,
                snapshot.PlayChipsAvailable,
                snapshot.PlayChipsInPlayEscrow,
                snapshot.PromoPrizeUsdCentsAvailable,
                snapshot.PromoPrizeUsdCentsPendingAudit,
                snapshot.RealTokensEnabled));
        });

        wallet.MapGet("/transactions", async (
            System.Security.Claims.ClaimsPrincipal principal,
            WalletQueryService queryService,
            HttpContext context,
            string? cursor,
            int? limit,
            CancellationToken ct) =>
        {
            if (!TryResolveUserId(principal, out Guid userId))
            {
                return ToUnauthorized(context);
            }

            if (limit.HasValue && (limit.Value < 1 || limit.Value > WalletQueryService.MaxPageSize))
            {
                return ToError(
                    context,
                    StatusCodes.Status400BadRequest,
                    "INVALID_PAGINATION",
                    $"El límite debe estar entre 1 y {WalletQueryService.MaxPageSize}.");
            }

            Guid? beforeEntryId = null;
            if (!string.IsNullOrWhiteSpace(cursor))
            {
                if (!Guid.TryParse(cursor, out Guid parsedCursor) || parsedCursor == Guid.Empty)
                {
                    return ToError(
                        context,
                        StatusCodes.Status400BadRequest,
                        "INVALID_CURSOR",
                        "El cursor de paginación no es válido.");
                }

                beforeEntryId = parsedCursor;
            }

            WalletMovementPage page = await queryService
                .GetMovementsAsync(userId, limit, beforeEntryId, ct);
            LedgerMovementItemDto[] items = page.Items
                .Select(movement => new LedgerMovementItemDto(
                    movement.TransactionId,
                    MapTransactionType(movement.TransactionType),
                    MapCurrencyDomain(movement.CurrencyDomain),
                    MapDirection(movement.Direction),
                    movement.AmountMinorUnits,
                    movement.CreatedAtUtc))
                .ToArray();
            return Results.Ok(new PagedWalletHistoryResponse(items, page.NextCursor?.ToString()));
        });

        return app;
    }

    private static bool TryResolveUserId(System.Security.Claims.ClaimsPrincipal principal, out Guid userId)
    {
        string? subject = principal.FindFirst("sub")?.Value;
        return Guid.TryParse(subject, out userId) && userId != Guid.Empty;
    }

    private static IResult ToUnauthorized(HttpContext context) =>
        ToError(
            context,
            StatusCodes.Status401Unauthorized,
            "UNAUTHORIZED",
            "Se requiere autenticación Bearer válida.");

    private static IResult ToError(HttpContext context, int statusCode, string code, string message)
    {
        Guid correlationId = context.Items["X-Correlation-Id"] is Guid existing ? existing : Guid.Empty;
        return Results.Json(new ApiErrorResponse(code, message, correlationId), statusCode: statusCode);
    }

    private static string MapTransactionType(LedgerTransactionType transactionType) => transactionType switch
    {
        LedgerTransactionType.WelcomeBonusChips => "WELCOME_BONUS_CHIPS",
        LedgerTransactionType.SocialChipPurchase => "SOCIAL_CHIP_PURCHASE",
        LedgerTransactionType.TableBuyIn => "TABLE_BUY_IN",
        LedgerTransactionType.TableCashOut => "TABLE_CASH_OUT",
        LedgerTransactionType.HandSettlement => "HAND_SETTLEMENT",
        LedgerTransactionType.FreerollPrizeAward => "FREEROLL_PRIZE_AWARD",
        LedgerTransactionType.FreerollPrizeDisbursement => "FREEROLL_PRIZE_DISBURSEMENT",
        LedgerTransactionType.EscrowRecovery => "ESCROW_RECOVERY",
        _ => throw new ArgumentOutOfRangeException(nameof(transactionType), transactionType, "Tipo de transacción no soportado.")
    };

    private static string MapCurrencyDomain(CurrencyDomain domain) => domain switch
    {
        CurrencyDomain.PlayChips => "PLAY_CHIPS",
        CurrencyDomain.PromoPrizeUsd => "PROMO_PRIZE_USD",
        CurrencyDomain.RealTokens => "REAL_TOKENS",
        _ => throw new ArgumentOutOfRangeException(nameof(domain), domain, "Dominio monetario no soportado.")
    };

    private static string MapDirection(EntryDirection direction) => direction switch
    {
        EntryDirection.Debit => "DEBIT",
        EntryDirection.Credit => "CREDIT",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Dirección contable no soportada.")
    };
}

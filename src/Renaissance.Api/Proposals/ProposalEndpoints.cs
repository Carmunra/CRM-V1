using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Proposals;

public static class ProposalEndpoints
{
    public static void MapProposalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var collection = endpoints.MapGroup("/api/opportunities/{opportunityId:guid}/proposals")
            .RequireAuthorization(AuthorizationPolicies.Sales);
        collection.MapGet("", async (Guid opportunityId, ProposalService service, CancellationToken cancellationToken) =>
        {
            var proposals = await service.ListAsync(opportunityId, cancellationToken);
            return proposals is null ? Results.NotFound() : Results.Ok(proposals);
        });
        collection.MapPost("", (Guid opportunityId, SaveProposalRequest request, ClaimsPrincipal actor,
            ProposalService service, CancellationToken cancellationToken) => SaveAsync(
            () => service.CreateAsync(opportunityId, ActorId(actor), IsMaster(actor), request, cancellationToken),
            proposal => Results.Created($"/api/proposals/{proposal.Id}", proposal)));

        var item = endpoints.MapGroup("/api/proposals/{id:guid}").RequireAuthorization(AuthorizationPolicies.Sales);
        item.MapGet("", async (Guid id, ProposalService service, CancellationToken cancellationToken) =>
        {
            var proposal = await service.GetAsync(id, cancellationToken);
            return proposal is null ? Results.NotFound() : Results.Ok(proposal);
        });
        item.MapPut("", async (Guid id, SaveProposalRequest request, ClaimsPrincipal actor, ProposalService service,
            IAuthorizationService authorization, CancellationToken cancellationToken) =>
        {
            var canEditOthers = await authorization.AuthorizeAsync(actor, AuthorizationPolicies.CommercialManager);
            return await SaveAsync(
                () => service.UpdateAsync(id, ActorId(actor), canEditOthers.Succeeded, request, cancellationToken), Results.Ok);
        });
        item.MapPost("/approval", (Guid id, ProposalApprovalRequest request, ClaimsPrincipal actor,
            ProposalService service, CancellationToken cancellationToken) => SaveAsync(
            () => service.DecideApprovalAsync(id, ActorId(actor), request, cancellationToken), Results.Ok))
            .RequireAuthorization(AuthorizationPolicies.CommercialManager);

        item.MapGet("/versions", async (Guid id, ProposalService service, CancellationToken cancellationToken) =>
        {
            var versions = await service.ListVersionsAsync(id, cancellationToken);
            return versions is null ? Results.NotFound() : Results.Ok(versions);
        });
        item.MapPost("/versions", async (Guid id, IssueProposalVersionRequest request, ClaimsPrincipal actor,
            ProposalService service, IAuthorizationService authorization, CancellationToken cancellationToken) =>
        {
            var canEditOthers = await authorization.AuthorizeAsync(actor, AuthorizationPolicies.CommercialManager);
            try
            {
                var result = await service.IssueVersionAsync(id, ActorId(actor), canEditOthers.Succeeded, request, cancellationToken);
                if (result is null) return Results.NotFound();
                return result.IsNew
                    ? Results.Created($"/api/proposal-versions/{result.Version.Id}", result.Version)
                    : Results.Ok(result.Version);
            }
            catch (ProposalValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (Exception error) when (error is ProposalRevisionConflictException or DbUpdateConcurrencyException or DbUpdateException)
            {
                return Results.Conflict(new { error = "A proposta foi atualizada ou emitida simultaneamente. Recarregue antes de tentar novamente." });
            }
        });

        var versions = endpoints.MapGroup("/api/proposal-versions/{versionId:guid}")
            .RequireAuthorization(AuthorizationPolicies.Sales);
        versions.MapGet("", async (Guid versionId, ProposalService service, CancellationToken cancellationToken) =>
        {
            var version = await service.GetVersionAsync(versionId, cancellationToken);
            return version is null ? Results.NotFound() : Results.Ok(version);
        });
        versions.MapGet("/pdf", async (Guid versionId, ProposalService service, CancellationToken cancellationToken) =>
        {
            var rendered = await service.RenderVersionPdfAsync(versionId, cancellationToken);
            return rendered is null
                ? Results.NotFound()
                : Results.File(rendered.Value.Bytes, "application/pdf", rendered.Value.FileName);
        });
        versions.MapPost("/send", async (Guid versionId, RecordProposalSendRequest request, ClaimsPrincipal actor,
            ProposalService service, IAuthorizationService authorization, CancellationToken cancellationToken) =>
        {
            var canEditOthers = await authorization.AuthorizeAsync(actor, AuthorizationPolicies.CommercialManager);
            return await ExecuteVersionActionAsync(
                () => service.RecordSendAsync(versionId, ActorId(actor), canEditOthers.Succeeded, request, cancellationToken));
        });
        versions.MapPost("/outcome", async (Guid versionId, RecordProposalOutcomeRequest request, ClaimsPrincipal actor,
            ProposalService service, IAuthorizationService authorization, CancellationToken cancellationToken) =>
        {
            var canEditOthers = await authorization.AuthorizeAsync(actor, AuthorizationPolicies.CommercialManager);
            return await ExecuteVersionActionAsync(
                () => service.RecordOutcomeAsync(versionId, ActorId(actor), canEditOthers.Succeeded, request, cancellationToken));
        });
    }

    private static async Task<IResult> ExecuteVersionActionAsync(Func<Task<ProposalVersionView?>> action)
    {
        try
        {
            var updated = await action();
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        }
        catch (ProposalValidationException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
    }

    private static async Task<IResult> SaveAsync(Func<Task<ProposalView?>> save, Func<ProposalView, IResult> response)
    {
        try
        {
            var proposal = await save();
            return proposal is null ? Results.NotFound() : response(proposal);
        }
        catch (ProposalValidationException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (Exception error) when (error is ProposalRevisionConflictException or DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { error = "A proposta foi atualizada. Carregue a revisão atual antes de salvar." });
        }
    }

    private static Guid ActorId(ClaimsPrincipal actor) => Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    private static bool IsMaster(ClaimsPrincipal actor) => actor.HasClaim(JwtSessionService.GlobalMasterClaim, "true");
}

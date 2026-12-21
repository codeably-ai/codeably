using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the server half of shape_poc — a draft through the import's own checks, bound to the
/// conversation; later only its data and sign-in change; a taken address refused. 2026-12-20-7534a: company sign-in is offered on
/// every target, the PoC is named, and no POC_SIGN_IN variable is written.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocShaperTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    [Fact]
    public async Task Shape_ANewPoc_IsADraft_WithItsData_BoundToTheConversation()
    {
        var answer = await ShapeAsync("conv-new", "Shop", "shape-shop", PocDatabaseKinds.Database);

        answer.Created.Should().BeTrue(answer.Said);
        await fixture.SeedAsync(async db =>
        {
            var poc = await db.Set<Poc>().SingleAsync(p => p.Id == answer.PocId);
            (poc.State, poc.DatabaseKind, poc.Address).Should().Be((PocStates.Drafting, PocDatabaseKinds.Database, "shape-shop"));
            (await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == "conv-new")).PocId.Should().Be(poc.Id);
        });
    }

    [Fact]
    public async Task Shape_Again_ChangesTheDataOnly_AndRefusesANewTitle()
    {
        var first = await ShapeAsync("conv-again", "Cart", "shape-cart", PocDatabaseKinds.Database);

        (await ShapeAsync("conv-again", "Basket", "shape-cart", PocDatabaseKinds.Database)).PocId.Should().BeNull("the title stays");
        var second = await ShapeAsync("conv-again", "Cart", "shape-cart", PocDatabaseKinds.None);

        (second.PocId, second.Created).Should().Be((first.PocId, false));
        await fixture.SeedAsync(async db => (await db.Set<Poc>().SingleAsync(p => p.Id == first.PocId)).DatabaseKind.Should().Be(PocDatabaseKinds.None));
    }

    [Fact]
    public async Task Shape_ATakenAddress_IsRefused()
    {
        await ShapeAsync("conv-first", "Blog", "shape-blog", PocDatabaseKinds.None);

        (await ShapeAsync("conv-second", "Blog two", "shape-blog", PocDatabaseKinds.None)).PocId.Should().BeNull();
    }

    [Fact]
    public async Task Shape_CompanySignIn_IsANamedPoc_WithoutTheSignInVariable()
    {
        var answer = await ShapeAsync("conv-sso", "Desk", "shape-desk", PocDatabaseKinds.None, signIn: true);

        answer.Created.Should().BeTrue(answer.Said);
        await fixture.SeedAsync(async db =>
        {
            var poc = await db.Set<Poc>().SingleAsync(p => p.Id == answer.PocId);
            poc.SignInMode.Should().Be(PocSignInModes.Named);
            PocPlainVariables.Parse(poc.PlainVariablesJson).Should().NotContain(v => v.Name == PocShapeChoices.SignInVariable);
        });
    }

    private async Task<PocShapeAnswer> ShapeAsync(string conversation, string title, string address, string data, bool signIn = false)
    {
        await fixture.SeedAsync(async db =>
        {
            if (await db.Set<SpecDialogSession>().AnyAsync(s => s.SessionId == conversation)) return;
            db.Add(new SpecDialogSession
            {
                SessionId = conversation, Platform = "dashboard", ThreadId = conversation, ChannelId = conversation,
                UserId = "ann-person", Project = "poc-ann", Origin = SpecDialogOrigin.Poc,
            });
            await db.SaveChangesAsync();
        });
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<PocChatPosters>().Remember(conversation, Ann());
        return await scope.ServiceProvider.GetRequiredService<IPocShaper>().ShapeAsync(
            new PocShapeOrder(conversation, title, address, data, signIn, PocShapeChoices.PlainLook, null), CancellationToken.None);
    }

    private static ClaimsPrincipal Ann() =>
        new(new ClaimsIdentity([new Claim("sub", "ann-person"), new Claim("groups", PocsAuthorityFixture.Ann)], "test", "sub", "roles"));
}

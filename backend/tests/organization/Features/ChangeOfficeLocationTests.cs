using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class ChangeOfficeLocationTests
{
    [Fact]
    public async Task Changing_the_location_updates_the_office_and_commits()
    {
        var office = NewOffice();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new ChangeOfficeLocationHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new ChangeOfficeLocation(office.Identifier, Location.From("Munich")),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        office.Location.ShouldBe(Location.From("Munich"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Relocating_an_unknown_office_is_not_found_and_nothing_is_committed()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new ChangeOfficeLocationHandler(HoldingNoOffice(), unitOfWork);

        var result = await handler.HandleAsync(
            new ChangeOfficeLocation(OfficeIdentifier.New(), Location.From("Munich")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("office.not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static Office NewOffice() =>
        Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));

    private static IOfficeRepository Holding(Office office)
    {
        var offices = Substitute.For<IOfficeRepository>();
        offices.GetByIdentifierAsync(office.Identifier, Arg.Any<CancellationToken>()).Returns(Result.Success(office));
        return offices;
    }

    private static IOfficeRepository HoldingNoOffice()
    {
        var offices = Substitute.For<IOfficeRepository>();
        offices.GetByIdentifierAsync(Arg.Any<OfficeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Office>(Error.NotFound("office.not_found", "No office has that identifier.")));
        return offices;
    }
}

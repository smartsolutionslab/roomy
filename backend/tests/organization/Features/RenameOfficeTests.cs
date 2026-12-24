using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class RenameOfficeTests
{
    [Fact]
    public async Task Renaming_an_office_to_a_free_name_updates_it_and_commits()
    {
        var office = NewOffice();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameOfficeHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameOffice(office.Identifier, OfficeName.From("Headquarters")),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        office.Name.ShouldBe(OfficeName.From("Headquarters"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_name_taken_by_another_office_of_the_company_is_rejected_and_nothing_is_committed()
    {
        var office = NewOffice();
        var offices = HoldingWithTakenName(office, OfficeName.From("Annex"));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameOfficeHandler(offices, unitOfWork);

        var result = await handler.HandleAsync(
            new RenameOffice(office.Identifier, OfficeName.From("Annex")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("office.name_taken");
        office.Name.ShouldBe(OfficeName.From("HQ"));
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Keeping_the_current_name_does_not_clash_with_the_office_itself()
    {
        var office = NewOffice();
        var offices = HoldingWithTakenName(office, office.Name);
        var handler = new RenameOfficeHandler(offices, Substitute.For<IUnitOfWork>());

        var result = await handler.HandleAsync(
            new RenameOffice(office.Identifier, OfficeName.From("HQ")),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        office.Name.ShouldBe(OfficeName.From("HQ"));
    }

    [Fact]
    public async Task Renaming_an_unknown_office_is_not_found_and_nothing_is_committed()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameOfficeHandler(HoldingNoOffice(), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameOffice(OfficeIdentifier.New(), OfficeName.From("Headquarters")),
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

    private static IOfficeRepository HoldingWithTakenName(Office office, OfficeName taken)
    {
        var offices = Holding(office);
        offices.ExistsByNameAsync(office.CompanyIdentifier, taken, Arg.Any<CancellationToken>()).Returns(true);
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

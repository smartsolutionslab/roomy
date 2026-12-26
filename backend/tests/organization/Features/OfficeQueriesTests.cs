using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Application.Queries.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class OfficeQueriesTests
{
    private readonly IOfficeRepository offices = Substitute.For<IOfficeRepository>();

    [Fact]
    public async Task Listing_offices_returns_every_office()
    {
        Office[] all = [NewOffice("Annex"), NewOffice("HQ")];
        offices.GetAllAsync(Arg.Any<CancellationToken>()).Returns(all);

        var result = await new ListOfficesHandler(offices).HandleAsync(new ListOffices(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(all);
    }

    [Fact]
    public async Task Listing_offices_when_there_are_none_succeeds_with_an_empty_list()
    {
        offices.GetAllAsync(Arg.Any<CancellationToken>()).Returns([]);

        var result = await new ListOfficesHandler(offices).HandleAsync(new ListOffices(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Getting_an_office_returns_the_office_with_that_identifier()
    {
        var office = NewOffice("HQ");
        offices.GetByIdentifierAsync(office.Identifier, Arg.Any<CancellationToken>()).Returns(Result.Success(office));

        var result = await new GetOfficeHandler(offices).HandleAsync(new GetOffice(office.Identifier), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(office);
    }

    [Fact]
    public async Task Getting_an_unknown_office_is_not_found()
    {
        var identifier = OfficeIdentifier.New();
        var notFound = Error.NotFound("office.not_found", "absent");
        offices.GetByIdentifierAsync(identifier, Arg.Any<CancellationToken>()).Returns(Result.Failure<Office>(notFound));

        var result = await new GetOfficeHandler(offices).HandleAsync(new GetOffice(identifier), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(notFound);
    }

    private static Office NewOffice(string name) =>
        Office.Create(CompanyIdentifier.New(), OfficeName.From(name), Location.From("Berlin"));
}

using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Application.Ports;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Application.Queries.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Search;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class ListEmployeesTests
{
    [Fact]
    public async Task It_returns_the_directory_page_for_the_term_and_the_page_asked_for()
    {
        var term = SearchTerm.From("hanah");
        var request = PageRequest.From("cursor-2", limit: 1);
        var page = new Page<EmployeeListItem>(
            [new EmployeeListItem(EmployeeIdentifier.New(), EmployeeName.From("Hannah Schmidt"))],
            "cursor-3");
        var directory = Substitute.For<IEmployeeDirectory>();
        directory.GetAsync(term, request, Arg.Any<CancellationToken>()).Returns(page);
        var handler = new ListEmployeesHandler(directory);

        var result = await handler.HandleAsync(new ListEmployees(term, request), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(page);
    }
}

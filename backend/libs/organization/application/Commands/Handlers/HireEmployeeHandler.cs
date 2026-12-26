using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Ports;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;

public sealed class HireEmployeeHandler(
    ICompanyRepository companies,
    IEmployeeRepository employees,
    IInitialCredentialEncryptor credentialEncryptor,
    IUnitOfWork unitOfWork)
    : ICommandHandler<HireEmployee, HiredEmployee>
{
    public async Task<Result<HiredEmployee>> HandleAsync(HireEmployee command, CancellationToken cancellationToken)
    {
        var (name, email, role, initialPassword) = command;
        var company = await companies.GetSeededAsync(cancellationToken);
        if (company.IsFailure) return company.Error;

        var initialCredential = credentialEncryptor.Encrypt(initialPassword);
        var existing = await employees.GetByWorkEmailAsync(email, cancellationToken);
        if (existing.IsSuccess)
        {
            var rehiring = existing.Value.HireAgain(name, role, initialCredential);
            if (rehiring.IsFailure) return rehiring.Error;

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new HiredEmployee(existing.Value.Identifier, existing.Value.UserIdentifier);
        }

        var user = UserIdentifier.New();
        var employee = Employee.Hire(company.Value.Identifier, user, name, email, role, initialCredential);

        await employees.AddAsync(employee, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new HiredEmployee(employee.Identifier, user);
    }
}

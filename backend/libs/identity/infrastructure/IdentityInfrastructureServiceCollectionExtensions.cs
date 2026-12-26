using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Application.Commands;
using SmartSolutionsLab.Roomy.Identity.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Identity.Application.Ports;
using SmartSolutionsLab.Roomy.Identity.Application.Queries;
using SmartSolutionsLab.Roomy.Identity.Application.Queries.Handlers;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;
using SmartSolutionsLab.Roomy.SharedKernel.Guards;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure;

public static class IdentityInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityPersistence(this IServiceCollection services, string connectionString)
    {
        Ensure.That(connectionString).IsNotNullOrWhiteSpace();

        services.AddRoomyDbContext<IdentityDbContext>(connectionString)
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IUnitOfWork, IdentityUnitOfWork>();

        return services;
    }

    public static IServiceCollection AddKeycloakIdentityProvider(this IServiceCollection services, Uri baseAddress, KeycloakAdminOptions options)
    {
        Ensure.That(options.Realm).IsNotNullOrWhiteSpace();
        Ensure.That(options.AdminUsername).IsNotNullOrWhiteSpace();
        Ensure.That(options.AdminPassword).IsNotNullOrWhiteSpace();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(options)
            .AddSingleton<KeycloakAdminTokenCache>()
            .AddHttpClient<IIdentityProviderPort, KeycloakIdentityProvider>(httpClient => httpClient.BaseAddress = baseAddress);

        return services;
    }

    public static IServiceCollection AddIdentityUseCases(this IServiceCollection services)
    {
        services.AddScoped<ICommandHandler<RegisterUser>, RegisterUserHandler>()
            .AddScoped<ICommandHandler<GrantAdministrator>, GrantAdministratorHandler>()
            .AddScoped<IQueryHandler<ListUsers, Page<User>>, ListUsersHandler>()
            .AddScoped<IQueryHandler<GetUser, User>, GetUserHandler>()
            .AddScoped<IQueryHandler<GetCurrentAccount, User>, GetCurrentAccountHandler>();

        return services;
    }
}

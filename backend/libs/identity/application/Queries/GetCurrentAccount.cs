using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;

namespace SmartSolutionsLab.Roomy.Identity.Application.Queries;

public sealed record GetCurrentAccount(KeycloakSubjectIdentifier Subject) : IQuery<User>;

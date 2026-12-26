using SmartSolutionsLab.Roomy.Organization.Domain.Employees;

namespace SmartSolutionsLab.Roomy.Organization.Application.Ports;

public interface IInitialCredentialEncryptor
{
    EncryptedCredential Encrypt(string initialPassword);
}

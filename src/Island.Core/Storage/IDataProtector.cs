namespace Island.Core.Storage;

/// <summary>Encrypts what goes to disk.</summary>
public interface IDataProtector
{
    byte[] Protect(byte[] data);

    /// <exception cref="System.Security.Cryptography.CryptographicException">Not something this user wrote.</exception>
    byte[] Unprotect(byte[] data);
}

using System;
using System.IO;
using System.IO.IsolatedStorage;
using System.Security.Cryptography;
using System.Text;

public static class CredentialManager
{
    private const string CredentialsFileName = "app_credentials.bin";
    private static readonly byte[] AdditionalEntropy = Encoding.UTF8.GetBytes("YourAppSpecificSalt");

    public static void SaveCredentials(string username, string password, string tenant)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Username and password cannot be empty");

        // Combine credentials with a separator
        string credentials = $"{username}|||{password}|||{tenant}";
        byte[] credentialBytes = Encoding.UTF8.GetBytes(credentials);

        // Encrypt the data
        byte[] encryptedData = ProtectedData.Protect(
            credentialBytes,
            AdditionalEntropy,
            DataProtectionScope.CurrentUser
        );

        // Store in isolated storage
        using (IsolatedStorageFile isoStore = IsolatedStorageFile.GetUserStoreForApplication())
        using (var fileStream = new IsolatedStorageFileStream(
            CredentialsFileName,
            FileMode.Create,
            FileAccess.Write,
            isoStore))
        {
            fileStream.Write(encryptedData, 0, encryptedData.Length);
        }
    }

    public static (string username, string password, string tenant) LoadCredentials()
    {
        try
        {
            using (IsolatedStorageFile isoStore = IsolatedStorageFile.GetUserStoreForApplication())
            {
                if (!isoStore.FileExists(CredentialsFileName))
                    return (null, null, null);

                byte[] encryptedData;
                using (var fileStream = new IsolatedStorageFileStream(
                    CredentialsFileName,
                    FileMode.Open,
                    FileAccess.Read,
                    isoStore))
                {
                    encryptedData = new byte[fileStream.Length];
                    fileStream.Read(encryptedData, 0, encryptedData.Length);
                }

                // Decrypt the data
                byte[] decryptedBytes = ProtectedData.Unprotect(
                    encryptedData,
                    AdditionalEntropy,
                    DataProtectionScope.CurrentUser
                );

                string credentialString = Encoding.UTF8.GetString(decryptedBytes);
                Array.Clear(decryptedBytes, 0, decryptedBytes.Length); // Clear sensitive data

                // Split username and password
                var parts = credentialString.Split("|||");
                if (parts.Length != 3)
                    return (null, null, null);

                return (parts[0], parts[1], parts[2]);
            }
        }
        catch
        {
            // Handle decryption or file errors
            return (null, null, null);
        }
    }

    public static void DeleteCredentials()
    {
        using (IsolatedStorageFile isoStore = IsolatedStorageFile.GetUserStoreForApplication())
        {
            if (isoStore.FileExists(CredentialsFileName))
            {
                isoStore.DeleteFile(CredentialsFileName);
            }
        }
    }
}
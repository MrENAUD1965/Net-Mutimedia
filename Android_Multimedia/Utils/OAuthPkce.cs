using System;
using System.Security.Cryptography;
using System.Text;

namespace Android_Multimedia.Utils
{
    public static class OAuthPkce
    {
        public static (string codeVerifier, string codeChallenge) CreatePkcePair()
        {
            // Create a high-entropy random verifier between 43 and 128 chars
            var bytes = new byte[64];
            RandomNumberGenerator.Fill(bytes);
            var verifier = Base64UrlEncode(bytes);
            if (verifier.Length < 43) verifier = verifier.PadRight(43, 'A');

            using var sha = SHA256.Create();
            var challengeBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(verifier));
            var challenge = Base64UrlEncode(challengeBytes);

            return (verifier, challenge);
        }

        static string Base64UrlEncode(byte[] input)
        {
            var s = Convert.ToBase64String(input) // Regular base64
                .TrimEnd('=') // Remove any trailing '='s
                .Replace('+', '-') // 62nd char of encoding
                .Replace('/', '_'); // 63rd char of encoding
            return s;
        }
    }
}

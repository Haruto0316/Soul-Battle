using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Soul
{
    // Account keys are local to the player. The server stores only a public key fingerprint.
    static class PlayerKey
    {
        internal static string Location => Path.Combine(Application.persistentDataPath,"soul-account.key");

        internal static byte[] Create()
        {
            using var key = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
            return key.ExportCspBlob(true);
        }

        internal static byte[] Load(string path)
        {
            if (!File.Exists(path))
            {
                byte[] key = Create();
                using var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                file.Write(key,0,key.Length);
            }
            return File.ReadAllBytes(path);
        }

        static byte[] Message(Guid challenge, Guid session) =>
            Encoding.ASCII.GetBytes("Soul-game/login/1/" + challenge.ToString("N") + "/" + session.ToString("N"));

        // Fixed RSA-2048 modulus, exponent 65537, PKCS#1 signature.
        internal static byte[] Sign(byte[] privateKey, Guid challenge, Guid session)
        {
            using var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false };
            rsa.ImportCspBlob(privateKey);
            var proof = new byte[512];
            rsa.ExportParameters(false).Modulus.CopyTo(proof,0);
            rsa.SignData(Message(challenge,session),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1).CopyTo(proof,256);
            return proof;
        }

        internal static string Verify(Guid challenge, Guid session, byte[] proof)
        {
            if (challenge == Guid.Empty || proof == null || proof.Length != 512) return null;
            var modulus = new byte[256];
            var signature = new byte[256];
            Array.Copy(proof,modulus,256);
            Array.Copy(proof,256,signature,0,256);
            if (modulus[0] < 128 || (modulus[255] & 1) == 0) return null;
            try
            {
                using var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false };
                rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = new byte[] {1,0,1} });
                if (!rsa.VerifyData(Message(challenge,session),signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                    return null;
                using var hash = SHA256.Create();
                return Convert.ToBase64String(hash.ComputeHash(modulus));
            }
            catch (CryptographicException) { return null; }
        }
    }

    sealed class LeagueStore : IDisposable
    {
        readonly string path;
        readonly FileStream exclusive;
        internal readonly SeasonRules Rules;
        internal Season Data { get; private set; }

        internal LeagueStore(string directory)
        {
            Rules = JsonUtility.FromJson<SeasonRules>(Resources.Load<TextAsset>("Season").text);
            if (!Rules.Valid()) throw new InvalidDataException("Invalid Season.json");
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory,"league.json");
            exclusive = new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            try
            {
                Data = File.Exists(path) ? JsonUtility.FromJson<Season>(File.ReadAllText(path)) : new Season();
                if (Data == null || Data.accounts == null || Data.clans == null || Data.nextClan < 1)
                    throw new InvalidDataException("Invalid league archive");
            }
            catch { Dispose(); throw; }
        }

        internal void Save()
        {
            string temp = path+".tmp";
            using (var file = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(Data));
                file.Write(bytes,0,bytes.Length);
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
        }

        public void Dispose() => exclusive.Dispose();
    }
}

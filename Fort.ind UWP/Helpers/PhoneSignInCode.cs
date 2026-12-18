using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Fort.ind_UWP
{
    public static class PhoneSignInCode
    {
        public const int Length = 12;

        private const int GroupLength = 4;

        private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

        private const string SessionPrefix = "phone-";

        public static string Create()
        {
            var limit = byte.MaxValue + 1 - (byte.MaxValue + 1) % Alphabet.Length;
            var code = new StringBuilder(Length);
            var buffer = new byte[Length];
            using (var random = RandomNumberGenerator.Create())
            {
                while (code.Length < Length)
                {
                    random.GetBytes(buffer);
                    foreach (var value in buffer.Where(candidate => candidate < limit).Take(Length - code.Length))
                    {
                        code.Append(Alphabet[value % Alphabet.Length]);
                    }
                }
            }

            return code.ToString();
        }

        public static bool TryParse(string text, out string code)
        {
            code = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var typed = new string(text.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            if (!IsCode(typed)) return false;

            code = typed;
            return true;
        }

        public static string Format(string code)
        {
            return IsCode(code)
                   ? string.Join("-", Enumerable.Range(0, Length / GroupLength)
                                                .Select(group => code.Substring(group * GroupLength, GroupLength)))
                   : "";
        }

        public static string ToSpeech(string code)
        {
            return IsCode(code) ? string.Join(" ", code.ToCharArray()) : "";
        }

        public static string ToSession(string code)
        {
            return SessionPrefix + code;
        }

        public static string FromSession(string session)
        {
            if (session == null || !session.StartsWith(SessionPrefix, StringComparison.Ordinal)) return null;

            var code = session.Substring(SessionPrefix.Length);
            return IsCode(code) ? code : null;
        }

        private static bool IsCode(string value)
        {
            return value != null
                   && value.Length == Length
                   && value.All(character => Alphabet.IndexOf(character) >= 0);
        }
    }
}

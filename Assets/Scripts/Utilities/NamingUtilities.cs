using System;
using System.Text;
using UnityEngine;

namespace LLMVRPrototype
{
    public static class NamingUtilities
    {

        /// <summary>
        /// Generates a unique identifier using the specified prefix.
        /// Possible output: user_f47ac10b58cc4372a5670e02b2c3d479
        /// </summary>
        public static string GenerateId(string prefix)
        {
            return $"{MakeSlug(prefix)}_{Guid.NewGuid():N}";
        }

        /// <summary>
        /// Convert text into a normalized, URL-friendly string.
        /// Possible output: hello-world
        /// </summary>
        public static string MakeSlug(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var result = new StringBuilder();
            bool separatorPending = false;

            foreach (char character in value.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(character))
                {
                    if (separatorPending && result.Length > 0)
                        result.Append('-');

                    result.Append(character);
                    separatorPending = false;
                }
                else
                {
                    separatorPending = true;
                }
            }

            return result.ToString().Trim('-');
        }

        /// <summary>
        /// Normalizes a name by trimming it, converting it to lowercase, and removing non-alphanumeric characters.
        /// </summary>
        public static string NormalizeName(string value)
        {
            string normalized = NormalizesString(value);
            var builder = new StringBuilder(normalized.Length);

            foreach (char character in normalized)
            {
                if (char.IsLetterOrDigit(character))
                    builder.Append(character);
            }

            return builder.ToString();
        }

        public static string NormalizesString(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Determines whether two names match after normalization.
        /// </summary>
        public static bool NamesMatch(string first, string second)
        {
            return !string.IsNullOrWhiteSpace(first) &&
                   !string.IsNullOrWhiteSpace(second) &&
                   NamingUtilities.NormalizeName(first) == NamingUtilities.NormalizeName(second);
        }

        public static string SanitizeFileName(string fileName)
        {
            foreach (char invalidCharacter in System.IO.Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalidCharacter, '-');
            }

            return fileName.Trim();
        }
    }
}

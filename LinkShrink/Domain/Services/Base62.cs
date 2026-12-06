using System.Globalization;
using System.Text;

namespace LinkShrink.Domain.Services;

public static class Base62
{
    private const string EncodeCharacters = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const int Base = 62;
    private static readonly int[] DecodeCharacters = CreateDecodeCharacters();

    public static string Encode(long value)
    {
        if (value < 0)
        {
            throw new ArgumentException($"Base62.encode requires a positive value, got : {value}");
        }

        if (value == 0)
        {
            return "0";
        }

        var buffer = new char[11];
        var index = buffer.Length;

        while (value > 0)
        {
            buffer[--index] = EncodeCharacters[(int)(value % Base)];
            value /= Base;
        }

        return new string(buffer, index, buffer.Length - index);
    }

    public static long Decode(string? encoded)
    {
        if (encoded is null)
        {
            throw new ArgumentException("Base62.encode requires a non-null value, got : null");
        }

        if (encoded.Length == 0)
        {
            throw new ArgumentException("Base62.encode requires a non-empty string, got : \"\"");
        }

        long result = 0;

        for (var index = 0; index < encoded.Length; index++)
        {
            var character = encoded[index];
            if (character >= DecodeCharacters.Length)
            {
                throw new ArgumentException($"Invalid Base62 character '{character}' at index {index} in \"{encoded}\"");
            }

            var digit = DecodeCharacters[character];
            if (digit == -1)
            {
                throw new ArgumentException($"Invalid Base62 character '{character}' in \"{encoded}\"");
            }

            if (result > (long.MaxValue - digit) / Base)
            {
                throw new ArgumentException($"Base62 string \"{encoded}\" decodes to a value exceeding Long.MAX_VALUE");
            }

            result = result * Base + digit;
        }

        return result;
    }

    public static string DebugDecode(string? encoded)
    {
        var value = Decode(encoded);
        var input = encoded!;
        var builder = new StringBuilder();
        builder.Append("Base62 debug: \"").Append(input).AppendLine("\"");
        builder.Append("  length : ").Append(input.Length).AppendLine(" chars");
        builder.AppendLine("  digits :");

        for (var index = 0; index < input.Length; index++)
        {
            var character = input[index];
            var digit = DecodeCharacters[character];
            var power = input.Length - 1 - index;
            string powerString;

            if (power <= 12)
            {
                long powerValue = 1;
                for (var exponent = 0; exponent < power; exponent++)
                {
                    powerValue = unchecked(powerValue * Base);
                }

                powerString = powerValue.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                powerString = $"62^{power}";
            }

            builder.AppendFormat(
                CultureInfo.InvariantCulture,
                "    [{0,2}]  '{1}'  digit={2,2}  weight=62^{3}={4}{5}",
                index,
                character,
                digit,
                power,
                powerString,
                Environment.NewLine);
        }

        var reEncoded = Encode(value);
        builder.Append("  decoded value : ").Append(value).AppendLine();
        builder.Append("  re-encoded    : ").Append(reEncoded);
        if (reEncoded == input)
        {
            builder.Append("  (round-trip OK)");
        }
        else
        {
            builder.Append("  *** round-trip MISMATCH — input may have leading zeros ***");
        }

        return builder.ToString();
    }

    public static string DebugEncode(long value)
    {
        if (value < 0)
        {
            throw new ArgumentException($"Base62.debugEncode requires a non-negative value, got: {value}");
        }

        var builder = new StringBuilder();
        builder.Append("Base62 debug encode: ").Append(value).AppendLine();

        if (value == 0)
        {
            builder.AppendLine("  value is 0 → result is \"0\"");
            return builder.ToString();
        }

        builder.AppendLine("  division steps (least-significant digit first):");
        var remaining = value;
        var step = 0;
        var result = new StringBuilder();

        while (remaining > 0)
        {
            var quotient = remaining / Base;
            var remainder = (int)(remaining % Base);
            var character = EncodeCharacters[remainder];
            result.Insert(0, character);
            builder.AppendFormat(
                CultureInfo.InvariantCulture,
                "    step {0,2} : {1} ÷ 62 = {2}  remainder {3} → '{4}'{5}",
                step++,
                remaining,
                quotient,
                remainder,
                character,
                Environment.NewLine);
            remaining = quotient;
        }

        builder.Append("  digits reversed : ").Append(result).AppendLine();
        builder.Append("  encoded result  : ").Append(Encode(value)).AppendLine();
        return builder.ToString();
    }

    private static int[] CreateDecodeCharacters()
    {
        var characters = new int[128];
        Array.Fill(characters, -1);
        for (var index = 0; index < EncodeCharacters.Length; index++)
        {
            characters[EncodeCharacters[index]] = index;
        }

        return characters;
    }
}

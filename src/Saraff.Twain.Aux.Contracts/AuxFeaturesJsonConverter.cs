using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Saraff.Twain.Aux.Contracts;

/// <summary>
/// Serializes <see cref="AuxFeatures"/> as a number so older clients can read new flags,
/// while still accepting the legacy comma-separated string form.
/// </summary>
internal sealed class AuxFeaturesJsonConverter : JsonConverter<AuxFeatures>
{
    public override AuxFeatures Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return AuxFeatures.None;
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            return (AuxFeatures)reader.GetInt32();
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (text is null || text.Trim().Length == 0)
            {
                return AuxFeatures.None;
            }

            if (Enum.TryParse<AuxFeatures>(text, ignoreCase: true, out var parsed))
            {
                return parsed;
            }

            var result = AuxFeatures.None;
            foreach (var part in text.Split(','))
            {
                var name = part.Trim();
                if (name.Length == 0)
                {
                    continue;
                }

                if (int.TryParse(name, out var numeric))
                {
                    result |= (AuxFeatures)numeric;
                }
                else if (Enum.TryParse<AuxFeatures>(name, ignoreCase: true, out var value))
                {
                    result |= value;
                }
            }

            return result;
        }

        throw new JsonException("Expected a number or string for AuxFeatures.");
    }

    public override void Write(Utf8JsonWriter writer, AuxFeatures value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue((int)value);
    }
}

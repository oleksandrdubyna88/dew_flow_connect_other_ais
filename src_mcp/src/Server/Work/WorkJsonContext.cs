using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server.Work;

/// <summary>The JSON of a run's own files — <c>work/run.json</c>, the task files and the claim of a branch (epoch 3 E5 s5): the story's own context, so no task of E5 edits <c>ServerJsonContext</c>. Strict: an unknown member, a missing or null member is a file that is not read.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(WorkRunRecord))]
[JsonSerializable(typeof(WorkTaskRecord))]
[JsonSerializable(typeof(BranchClaimRecord))]
internal sealed partial class WorkJsonContext : JsonSerializerContext;

/// <summary>The one strict reader of the files of a run: a text that does not parse, names a member twice, or does not fit the type is no file — never a value that makes the run throw.</summary>
internal static class WorkJson
{
    /// <summary>The value of <paramref name="text"/>, or null when it is not a strict document of the type.</summary>
    public static T? TryRead<T>(string text, JsonTypeInfo<T> info)
        where T : class
    {
        try
        {
            return HasDoubledMember(text) ? null : JsonSerializer.Deserialize(text, info);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The bounded read of a regular file (<see cref="BoundedFile"/>: no link, a size limit), made again when a writer REPLACED the file while it was opened — a rename is the writer's whole step, and a reader must see the old whole file or the new one, never "not readable".
    /// </summary>
    public static BoundedRead ReadWhole(string file, int maxBytes)
    {
        BoundedRead read = new BoundedRead.Absent();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            read = BoundedFile.ReadRegular(file, maxBytes);
            if (read is not BoundedRead.Refused refused || !refused.Failure.Contains("replaced", StringComparison.Ordinal))
            {
                return read;
            }

            Thread.Yield();
        }

        return read;
    }

    /// <summary>True when an object of the text has a member twice (the JSON library keeps the last one and says nothing), or when a name is not valid text.</summary>
    internal static bool HasDoubledMember(string text)
    {
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text));
            var names = new Stack<HashSet<string>>();
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        names.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.EndObject:
                        names.Pop();
                        break;
                    case JsonTokenType.PropertyName:
                        if (!names.Peek().Add(reader.GetString() ?? string.Empty))
                        {
                            return true;
                        }

                        break;
                }
            }

            return false;
        }
        catch (JsonException)
        {
            return false; // the parse refuses it
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }
}

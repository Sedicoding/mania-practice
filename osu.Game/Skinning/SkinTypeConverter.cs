using System;
using System.Linq;
using Newtonsoft.Json;

namespace osu.Game.Skinning
{
    /// <summary>
    /// Resolves serialised skin component types by full type name while ignoring assembly version information.
    /// Custom skins exported by other osu!lazer versions include assembly-qualified type names whose version
    /// numbers do not match the local build, which causes Newtonsoft.Json's default Type converter to fail.
    /// </summary>
    internal class SkinTypeConverter : JsonConverter<Type>
    {
        public override Type? ReadJson(JsonReader reader, Type objectType, Type? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            if (reader.TokenType != JsonToken.String)
                throw new JsonSerializationException($"Unexpected token {reader.TokenType} when resolving a skin component type.");

            string raw = reader.Value?.ToString() ?? string.Empty;
            string typeName = raw.Split(',')[0].Trim();

            if (string.IsNullOrEmpty(typeName))
                return null;

            // Try direct resolution first, then ignore assembly version by searching loaded assemblies.
            Type? resolved = Type.GetType(typeName);

            if (resolved == null)
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    resolved = assembly.GetType(typeName, false, false);

                    if (resolved != null)
                        break;
                }
            }

            if (resolved == null)
            {
                // Last-resort simple-name match against loaded assemblies for old namespaces.
                string simpleName = typeName.Split('.').Last();

                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        resolved = assembly.GetTypes().FirstOrDefault(t => t.Name.Equals(simpleName, StringComparison.Ordinal)
                                                                          && typeof(osu.Framework.Graphics.Drawable).IsAssignableFrom(t));

                        if (resolved != null)
                            break;
                    }
                    catch
                    {
                        // Dynamic/reflection-only assemblies may fail to enumerate types.
                    }
                }
            }

            if (resolved == null)
                throw new JsonSerializationException($"Could not resolve skin component type '{typeName}'.");

            return resolved;
        }

        public override void WriteJson(JsonWriter writer, Type? value, JsonSerializer serializer)
        {
            writer.WriteValue(value?.AssemblyQualifiedName);
        }
    }
}

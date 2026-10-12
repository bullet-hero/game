using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace BH.UNINS
{
    /// <summary> <c>unins000.json</c>, written by the build beside the player: what the build put into this
    /// folder. The uninstaller removes these names and nothing else. </summary>
    public sealed class UninstallManifest
    {
        /// <summary> The manifest's file name, beside the uninstaller. </summary>
        public const string FileName = "unins000.json";

        /// <summary> The game's name, for the console and for finding it running. </summary>
        public string Product { get; }

        /// <summary> Top-level names of the player: its files and folders, the .app bundle on macOS. </summary>
        public IReadOnlyList<string> Entries { get; }

        /// <summary> The uninstaller's own files, removed last. </summary>
        public IReadOnlyList<string> Uninstaller { get; }

        public UninstallManifest(string product, IReadOnlyList<string> entries, IReadOnlyList<string> uninstaller)
        {
            Product = product;
            Entries = entries;
            Uninstaller = uninstaller;
        }

        /// <summary> Reads a manifest; every name is checked to be a plain name in this folder. </summary>
        /// <exception cref="FormatException"> Not a manifest, or a name that reaches outside the folder.
        /// </exception>
        public static UninstallManifest Parse(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                var product = root.GetProperty("product").GetString();
                if (string.IsNullOrWhiteSpace(product)) throw new FormatException("product is empty.");

                return new UninstallManifest(product, Names(root, "entries"), Names(root, "uninstaller"));
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException ||
                                      e is InvalidOperationException)
            {
                throw new FormatException($"{FileName} is not readable: {e.Message}", e);
            }
        }

        /// <summary> The manifest as the build writes it. </summary>
        public string ToJson()
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteString("product", Product);
                WriteNames(writer, "entries", Entries);
                WriteNames(writer, "uninstaller", Uninstaller);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }

        /// <summary> Whether <paramref name="name"/> is one entry of this folder: no separator, no parent, no
        /// root. </summary>
        public static bool IsPlainName(string name)
            => !string.IsNullOrWhiteSpace(name) && name != "." && name != ".."
               && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && !Path.IsPathRooted(name);

        private static List<string> Names(JsonElement root, string property)
        {
            var names = new List<string>();
            foreach (var item in root.GetProperty(property).EnumerateArray())
            {
                var name = item.GetString();
                if (!IsPlainName(name)) throw new FormatException($"\"{name}\" in {property} is not a plain name.");
                names.Add(name);
            }

            return names;
        }

        private static void WriteNames(Utf8JsonWriter writer, string property, IReadOnlyList<string> names)
        {
            writer.WriteStartArray(property);
            foreach (var name in names) writer.WriteStringValue(name);
            writer.WriteEndArray();
        }
    }
}

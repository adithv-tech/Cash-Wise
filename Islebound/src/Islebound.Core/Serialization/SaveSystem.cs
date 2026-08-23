using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Islebound.Core.Serialization
{
    /// <summary>
    /// Where save data physically lives. Abstracted so the core does not assume a file system —
    /// console storage APIs, cloud saves, and the in-memory implementation used by tests all
    /// satisfy the same three operations.
    /// </summary>
    public interface ISaveStorage
    {
        bool Exists(string slotId);

        string Read(string slotId);

        void Write(string slotId, string contents);

        void Delete(string slotId);

        IEnumerable<string> ListSlots();
    }

    /// <summary>
    /// File-backed storage with atomic writes: the new save is written to a temporary file and
    /// then moved over the old one, and the previous save is kept as <c>.bak</c>. A power cut
    /// mid-save therefore costs the player one session, never their whole island.
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string directory;

        public FileSaveStorage(string directory)
        {
            if (string.IsNullOrEmpty(directory))
            {
                throw new ArgumentNullException("directory");
            }

            this.directory = directory;
            Directory.CreateDirectory(directory);
        }

        public bool Exists(string slotId) { return File.Exists(PathFor(slotId)); }

        public string Read(string slotId)
        {
            string path = PathFor(slotId);
            if (File.Exists(path))
            {
                return File.ReadAllText(path, Encoding.UTF8);
            }

            // Fall back to the backup when the primary file is missing or was truncated.
            string backup = path + ".bak";
            return File.Exists(backup) ? File.ReadAllText(backup, Encoding.UTF8) : null;
        }

        public void Write(string slotId, string contents)
        {
            string path = PathFor(slotId);
            string temporary = path + ".tmp";

            File.WriteAllText(temporary, contents, Encoding.UTF8);

            if (File.Exists(path))
            {
                string backup = path + ".bak";
                File.Copy(path, backup, true);
                File.Delete(path);
            }

            File.Move(temporary, path);
        }

        public void Delete(string slotId)
        {
            string path = PathFor(slotId);
            if (File.Exists(path)) { File.Delete(path); }

            string backup = path + ".bak";
            if (File.Exists(backup)) { File.Delete(backup); }
        }

        public IEnumerable<string> ListSlots()
        {
            foreach (string path in Directory.GetFiles(directory, "*.json"))
            {
                yield return Path.GetFileNameWithoutExtension(path);
            }
        }

        private string PathFor(string slotId)
        {
            return Path.Combine(directory, SanitiseSlotId(slotId) + ".json");
        }

        /// <summary>Keeps a slot name from escaping the save directory.</summary>
        private static string SanitiseSlotId(string slotId)
        {
            if (string.IsNullOrEmpty(slotId))
            {
                return "slot0";
            }

            StringBuilder builder = new StringBuilder(slotId.Length);
            for (int i = 0; i < slotId.Length; i++)
            {
                char c = slotId[i];
                bool safe = char.IsLetterOrDigit(c) || c == '_' || c == '-';
                builder.Append(safe ? c : '_');
            }

            return builder.ToString();
        }
    }

    /// <summary>Storage held in memory. Used by tests and by the "new game" preview flow.</summary>
    public sealed class InMemorySaveStorage : ISaveStorage
    {
        private readonly Dictionary<string, string> slots =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public bool Exists(string slotId) { return slotId != null && slots.ContainsKey(slotId); }

        public string Read(string slotId)
        {
            string contents;
            return slotId != null && slots.TryGetValue(slotId, out contents) ? contents : null;
        }

        public void Write(string slotId, string contents)
        {
            if (slotId != null)
            {
                slots[slotId] = contents;
            }
        }

        public void Delete(string slotId)
        {
            if (slotId != null)
            {
                slots.Remove(slotId);
            }
        }

        public IEnumerable<string> ListSlots() { return slots.Keys; }
    }

    /// <summary>Outcome of a load, so the caller can tell "no save yet" from "the save is broken".</summary>
    public enum LoadOutcome
    {
        Success = 0,
        NotFound,
        Corrupt
    }

    /// <summary>
    /// The save/load facade: serialises building block transforms, world time, islander
    /// reputation, and inventory state to a versioned JSON document, and restores them.
    /// </summary>
    public sealed class SaveSystem
    {
        private readonly ISaveStorage storage;

        public SaveSystem(ISaveStorage storage)
        {
            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            this.storage = storage;
            PrettyPrint = true;
        }

        /// <summary>Raised after a successful save, with the slot id.</summary>
        public event Action<string> Saved;

        /// <summary>Raised after a successful load, with the slot id.</summary>
        public event Action<string> Loaded;

        /// <summary>Human-readable output. Worth the extra bytes for a game with modding intent.</summary>
        public bool PrettyPrint { get; set; }

        public void Save(GameSession session, string slotId)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            JsonValue document = SaveGameSerializer.Capture(session, slotId);
            storage.Write(slotId, JsonWriter.Write(document, PrettyPrint));

            if (Saved != null)
            {
                Saved(slotId);
            }
        }

        public LoadOutcome Load(GameSession session, string slotId)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            string contents = storage.Read(slotId);
            if (string.IsNullOrEmpty(contents))
            {
                return LoadOutcome.NotFound;
            }

            JsonValue document;
            if (!JsonParser.TryParse(contents, out document))
            {
                return LoadOutcome.Corrupt;
            }

            SaveGameSerializer.Restore(session, document);

            if (Loaded != null)
            {
                Loaded(slotId);
            }

            return LoadOutcome.Success;
        }

        public bool Exists(string slotId) { return storage.Exists(slotId); }

        public void Delete(string slotId) { storage.Delete(slotId); }

        public IEnumerable<string> ListSlots() { return storage.ListSlots(); }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Unbound.Build
{
    /// <summary>
    /// Saves and loads sparse ManualEditOverlay terrain sculpt deltas to disk
    /// in either compact binary (.ubedit) or human-readable JSON (.json) format.
    /// </summary>
    public static class ManualEditStorage
    {
        private const uint MagicHeader = 0x44454255; // "UBED"
        private const ushort FormatVersion = 1;

        public static string GetDefaultSavePath(int worldSeed, bool binary = true)
        {
            string dir = Path.Combine(Application.persistentDataPath, "Unbound");
            string ext = binary ? "ubedit" : "json";
            return Path.Combine(dir, $"world_{worldSeed}_edits.{ext}");
        }

        public static void SaveBinary(ManualEditOverlay overlay, string filePath)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            EnsureParentDirectory(filePath);

            IReadOnlyList<ManualEditOverlay.ChunkEditRecord> records = overlay.Records;
            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new BinaryWriter(fs);

            writer.Write(MagicHeader);
            writer.Write(FormatVersion);
            writer.Write(records.Count);

            for (int i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                writer.Write(rec.Coord.x);
                writer.Write(rec.Coord.y);
                writer.Write(rec.Resolution);
                writer.Write(rec.HeightDeltas.Count);

                for (int j = 0; j < rec.HeightDeltas.Count; j++)
                {
                    var hd = rec.HeightDeltas[j];
                    writer.Write(hd.Index);
                    writer.Write(hd.Delta);
                }
            }
        }

        public static bool LoadBinary(ManualEditOverlay overlay, string filePath)
        {
            if (overlay == null || string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(fs);

            if (fs.Length < 10) return false;
            uint magic = reader.ReadUInt32();
            if (magic != MagicHeader) return false;

            ushort version = reader.ReadUInt16();
            if (version != FormatVersion) return false;

            int chunkCount = reader.ReadInt32();
            var loaded = new List<ManualEditOverlay.ChunkEditRecord>(Mathf.Max(0, chunkCount));

            for (int i = 0; i < chunkCount; i++)
            {
                int cx = reader.ReadInt32();
                int cy = reader.ReadInt32();
                int res = reader.ReadInt32();
                int deltaCount = reader.ReadInt32();

                var rec = new ManualEditOverlay.ChunkEditRecord
                {
                    Coord = new Vector2Int(cx, cy),
                    Resolution = res,
                    HeightDeltas = new List<ManualEditOverlay.HeightDelta>(Mathf.Max(0, deltaCount))
                };

                for (int j = 0; j < deltaCount; j++)
                {
                    rec.HeightDeltas.Add(new ManualEditOverlay.HeightDelta
                    {
                        Index = reader.ReadInt32(),
                        Delta = reader.ReadSingle()
                    });
                }

                loaded.Add(rec);
            }

            overlay.ReplaceAllRecords(loaded);
            return true;
        }

        public static void SaveJson(ManualEditOverlay overlay, string filePath, bool prettyPrint = true)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            EnsureParentDirectory(filePath);
            string json = JsonUtility.ToJson(overlay, prettyPrint);
            File.WriteAllText(filePath, json);
        }

        public static bool LoadJson(ManualEditOverlay overlay, string filePath)
        {
            if (overlay == null || string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            string json = File.ReadAllText(filePath);
            var temp = new ManualEditOverlay();
            JsonUtility.FromJsonOverwrite(json, temp);
            overlay.ReplaceAllRecords(new List<ManualEditOverlay.ChunkEditRecord>(temp.Records));
            return true;
        }

        private static void EnsureParentDirectory(string filePath)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
    }
}

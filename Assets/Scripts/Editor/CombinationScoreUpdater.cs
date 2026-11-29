#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using _Scripts.Combinations;
using UnityEditor;
using UnityEngine;

namespace _Scripts.Editor
{
    public static class CombinationScoreUpdater
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private const string ConfigFolder = "Assets/!Configs/Combinations";
        private const string Header = "| Id | Комбинация | Очки | Множитель |";
        private static readonly string TablePath = Path.Combine(
            Path.GetDirectoryName(Application.dataPath), "Dice Vice (obsidian)", "Основное", "Баланс комбинаций.md");

        private sealed class Row
        {
            public string Id;
            public int Points;
            public int Multiplier;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        [MenuItem("Tools/Balance/Apply Combination Table")]
        private static void ApplyTable()
        {
            try
            {
                var rows = ReadRows(TablePath);
                var configs = ReadConfigs();
                if (rows.Count != configs.Count)
                    throw new InvalidDataException($"Table contains {rows.Count} combinations, but {configs.Count} configs were found.");

                foreach (var row in rows)
                    if (!configs.ContainsKey(row.Id))
                        throw new InvalidDataException($"No config found for Id '{row.Id}'.");

                Undo.IncrementCurrentGroup();
                var group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Apply combination balance table");
                try
                {
                    for (var i = 0; i < rows.Count; i++)
                    {
                        var row = rows[i];
                        var config = configs[row.Id];
                        var serialized = new SerializedObject(config);
                        var points = serialized.FindProperty("<BasePoints>k__BackingField");
                        var multiplier = serialized.FindProperty("<Multiplier>k__BackingField");
                        var priority = serialized.FindProperty("<Priority>k__BackingField");
                        points.intValue = row.Points;
                        multiplier.intValue = row.Multiplier;
                        priority.intValue = (i + 1) * 10;
                        serialized.ApplyModifiedProperties();
                    }

                    Undo.CollapseUndoOperations(group);
                    AssetDatabase.SaveAssets();
                }
                catch
                {
                    Undo.RevertAllDownToGroup(group);
                    throw;
                }

                Debug.Log($"[Balance] Applied {rows.Count} combinations from {TablePath}.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Balance] Table was not applied: {exception.Message}");
                EditorUtility.DisplayDialog("Combination table error", exception.Message, "OK");
            }
        }

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private static List<Row> ReadRows(string path)
        {
            var lines = File.ReadAllLines(path);
            var headerIndex = Array.FindIndex(lines, IsHeader);
            if (headerIndex < 0 || Array.FindLastIndex(lines, IsHeader) != headerIndex)
                throw new InvalidDataException("Expected exactly one table with header: " + Header);
            if (headerIndex + 1 >= lines.Length || !IsSeparator(lines[headerIndex + 1]))
                throw new InvalidDataException("The table header must be followed by a Markdown separator.");

            var rows = new List<Row>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (var i = headerIndex + 2; i < lines.Length && lines[i].TrimStart().StartsWith("|"); i++)
            {
                var cells = lines[i].Trim().Split('|');
                if (cells.Length != 6 || cells[0].Length != 0 || cells[5].Length != 0)
                    throw new InvalidDataException($"Line {i + 1}: expected four table cells.");
                var id = cells[1].Trim();
                if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(cells[2]))
                    throw new InvalidDataException($"Line {i + 1}: Id and name are required.");
                if (!ids.Add(id)) throw new InvalidDataException($"Line {i + 1}: duplicate Id '{id}'.");
                if (!int.TryParse(cells[3].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var points) ||
                    !int.TryParse(cells[4].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var multiplier))
                    throw new InvalidDataException($"Line {i + 1}: points and multiplier must be non-negative integers.");
                rows.Add(new Row { Id = id, Points = points, Multiplier = multiplier });
            }
            if (rows.Count == 0) throw new InvalidDataException("The combination table is empty.");
            return rows;
        }

        private static bool IsHeader(string line)
        {
            var cells = line.Trim().Split('|');
            return cells.Length == 6 && cells[0].Length == 0 && cells[5].Length == 0 &&
                cells[1].Trim() == "Id" && cells[2].Trim() == "Комбинация" &&
                cells[3].Trim() == "Очки" && cells[4].Trim() == "Множитель";
        }

        private static bool IsSeparator(string line)
        {
            var cells = line.Trim().Split('|');
            if (cells.Length != 6 || cells[0].Length != 0 || cells[5].Length != 0) return false;
            for (var i = 1; i <= 4; i++)
            {
                var cell = cells[i].Trim().Trim(':');
                if (cell.Length < 3 || cell.Trim('-').Length != 0) return false;
            }
            return true;
        }

        private static Dictionary<string, CombinationConfig> ReadConfigs()
        {
            var configs = new Dictionary<string, CombinationConfig>(StringComparer.Ordinal);
            foreach (var guid in AssetDatabase.FindAssets("t:CombinationConfig", new[] { ConfigFolder }))
            {
                var config = AssetDatabase.LoadAssetAtPath<CombinationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (string.IsNullOrWhiteSpace(config.Id) || configs.ContainsKey(config.Id))
                    throw new InvalidDataException($"Config '{config.name}' has an empty or duplicate Id.");
                configs.Add(config.Id, config);
            }
            return configs;
        }
    }
}
#endif

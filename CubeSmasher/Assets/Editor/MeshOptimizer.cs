using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CubeSmasher.EditorTools
{
    /// <summary>
    /// Сжатие воксельных мешей. У мешей-ассетов нет импортера, поэтому галочка
    /// «Mesh Compression» в инспекторе недоступна — задаём через API.
    /// Позиции и нормали квантуются, для вокселей это почти бесплатно: 30-50% данных.
    ///
    /// Инструмент сам временно включает Read/Write (без него сжатие не работает)
    /// и выключает обратно, чтобы не тратить память в рантайме.
    ///
    /// Откат: git checkout -- "Assets/Prefabs/Voxel"
    /// </summary>
    public static class MeshOptimizer
    {
        private static readonly string[] Folders =
        {
            "Assets/Prefabs/Voxel/Cars/cars copy_split",
            "Assets/Prefabs/Voxel/Garage/Meshes",
        };

        [MenuItem("Tools/CubeSmasher/Меши/Сжать (Low)")]
        public static void CompressLow() => Run(ModelImporterMeshCompression.Low);

        [MenuItem("Tools/CubeSmasher/Меши/Сжать (Medium)")]
        public static void CompressMedium() => Run(ModelImporterMeshCompression.Medium);

        [MenuItem("Tools/CubeSmasher/Меши/Вернуть Read-Write")]
        public static void EnableReadWrite() => SetReadWrite(true);

        [MenuItem("Tools/CubeSmasher/Меши/Выключить Read-Write")]
        public static void DisableReadWrite() => SetReadWrite(false);

        private static void Run(ModelImporterMeshCompression compression)
        {
            List<string> paths = CollectMeshPaths();
            if (paths.Count == 0)
            {
                Debug.LogWarning("[MeshOptimizer] Меши не найдены. Проверь пути папок в Folders.");
                return;
            }

            SetReadWrite(true);

            int vertices = 0;
            int processed = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (mesh == null) continue;

                    vertices += mesh.vertexCount;

                    MeshUtility.SetMeshCompression(mesh, compression);
                    MeshUtility.Optimize(mesh);
                    EditorUtility.SetDirty(mesh);
                    processed++;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[MeshOptimizer] Прервано на этапе сжатия: " + e.Message);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            // Read/Write обратно выключаем: чтение вершин в рантайме игре не нужно
            SetReadWrite(false);

            Debug.Log($"[MeshOptimizer] {compression}: обработано {processed} мешей, " +
                      $"{vertices} вершин суммарно. Проверь машины в гараже и в игре, затем закоммить Assets/Prefabs/Voxel.");
        }

        private static List<string> CollectMeshPaths()
        {
            List<string> list = new List<string>();
            foreach (string folder in Folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    Debug.LogWarning("[MeshOptimizer] Нет папки: " + folder);
                    continue;
                }

                foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { folder }))
                    list.Add(AssetDatabase.GUIDToAssetPath(guid));
            }
            return list;
        }

        /// <summary>
        /// У мешей-ассетов флаг Read/Write живёт прямо в YAML, отдельного API нет,
        /// поэтому правим файл и просим Unity переимпортировать.
        /// </summary>
        private static void SetReadWrite(bool enabled)
        {
            string from = enabled ? "m_IsReadable: 0" : "m_IsReadable: 1";
            string to = enabled ? "m_IsReadable: 1" : "m_IsReadable: 0";

            foreach (string path in CollectMeshPaths())
            {
                string full = Path.GetFullPath(path);
                if (!File.Exists(full)) continue;

                string text = File.ReadAllText(full);
                if (!text.Contains(from)) continue;

                File.WriteAllText(full, text.Replace(from, to));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}

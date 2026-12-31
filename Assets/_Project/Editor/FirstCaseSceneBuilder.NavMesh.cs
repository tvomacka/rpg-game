using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace RpgGame.Editor
{
    /// <summary>The NavMesh baked from the scene's layout, saved as an asset beside the scene.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        private const string NavMeshFile = "NavMesh-Level.asset";

        private static void BakeNavMesh(NavMeshSurface surface, string path)
        {
            surface.BuildNavMesh();
            if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced no data.");

            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.31) A diagnostic for --red-load-api: the engine calls that are known to be dear, timed during a join
    // (main thread only), so a long step of ours says what inside it was long: «api MeshCollider.set_sharedMesh 412»
    // is collider cooking, «api Texture2D.Apply» texture upload, «api Object.Instantiate» cloning, and so on.
    // The patches themselves cost a little on every call: never on by default, and the totals of very frequent
    // calls (Object.get_name, SetActive) are inflated by it.
    internal static class LoadApi
    {
        static readonly (Type type, string name)[] Targets =
        {
            (typeof(MeshCollider), "set_sharedMesh"), (typeof(MeshCollider), "set_convex"),
            (typeof(Mesh), "set_vertices"), (typeof(Mesh), "set_normals"), (typeof(Mesh), "set_uv"), (typeof(Mesh), "set_triangles"),
            (typeof(Mesh), "SetVertices"), (typeof(Mesh), "SetNormals"), (typeof(Mesh), "SetUVs"), (typeof(Mesh), "SetColors"),
            (typeof(Mesh), "SetTriangles"), (typeof(Mesh), "SetIndices"), (typeof(Mesh), "RecalculateNormals"),
            (typeof(Mesh), "RecalculateBounds"), (typeof(Mesh), "RecalculateTangents"), (typeof(Mesh), "CombineMeshes"),
            (typeof(Mesh), "UploadMeshData"), (typeof(Mesh), "get_vertices"), (typeof(Mesh), "get_triangles"),
            (typeof(Texture2D), "Apply"), (typeof(Texture2D), "SetPixels32"), (typeof(Texture2D), "SetPixels"), (typeof(Texture2D), "SetPixelData"),
            (typeof(ImageConversion), "LoadImage"), (typeof(Texture2D), "Compress"),
            (typeof(UnityEngine.Object), "Instantiate"), (typeof(UnityEngine.Object), "Destroy"), (typeof(UnityEngine.Object), "get_name"),
            (typeof(GameObject), "AddComponent"), (typeof(GameObject), "SetActive"), (typeof(GameObject), ".ctor"),
            (typeof(Component), "GetComponentsInChildren"), (typeof(GameObject), "GetComponentsInChildren"), (typeof(Component), "GetComponentInChildren"),
            (typeof(Shader), "Find"), (typeof(Material), ".ctor"), (typeof(Renderer), "set_sharedMaterials"), (typeof(Renderer), "set_sharedMaterial"),
            (typeof(Transform), "SetParent"), (typeof(Physics), "SyncTransforms"), (typeof(Physics), "Raycast"), (typeof(Physics), "RaycastNonAlloc"),
            (typeof(Physics), "OverlapBox"), (typeof(Physics), "OverlapSphere"), (typeof(Physics), "BakeMesh"),
            (typeof(AssetBundle), "LoadFromMemory"), (typeof(AssetBundle), "LoadAsset"), (typeof(AudioClip), "Create"), (typeof(AudioClip), "SetData"),
            (typeof(Resources), "FindObjectsOfTypeAll"), (typeof(UnityEngine.Object), "FindObjectsOfType"), (typeof(UnityEngine.Object), "FindObjectOfType"),
        };
        [ThreadStatic] static int depth;
        internal static void Install(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(LoadApi).GetMethod(nameof(Before), BindingFlags.Static | BindingFlags.NonPublic));
            var postfix = new HarmonyMethod(typeof(LoadApi).GetMethod(nameof(After), BindingFlags.Static | BindingFlags.NonPublic));
            int patched = 0; var failed = new List<string>();
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var (type, name) in Targets)
            {
                var methods = new List<MethodBase>();
                if (name == ".ctor") methods.AddRange(type.GetConstructors(BindingFlags.Instance | BindingFlags.Public));
                else foreach (var m in type.GetMethods(all)) if (m.Name == name) methods.Add(m);
                foreach (var m in methods)
                {
                    if (m.IsAbstract || (m is MethodInfo mi && mi.ContainsGenericParameters) || m.GetMethodBody() == null) continue;
                    try { harmony.Patch(m, prefix, postfix); patched++; }
                    catch (Exception ex) { failed.Add(type.Name + "." + name + " (" + ex.GetType().Name + ")"); }
                }
            }
            Debug.Log("[Load trace] api: " + patched + " engine calls timed" + (failed.Count > 0 ? "; not: " + string.Join(", ", failed) : ""));
        }
        static void Before(out double __state)
        {
            // Only the outermost timed call counts (an Instantiate's own AddComponents are its).
            if (System.Threading.Thread.CurrentThread.ManagedThreadId != Packed.MainThread) { __state = -2; return; }
            __state = depth++ == 0 && LoadTrace.Running ? LoadTrace.NowMs : -1;
        }
        static void After(double __state, MethodBase __originalMethod, object[] __args, object __instance)
        {
            if (__state == -2) return;
            if (depth > 0) depth--;
            if (__state < 0) return;
            double ms = LoadTrace.NowMs - __state;
            LoadTrace.Add("api " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name, ms);
            // (which texture: the per-texture cost of decoding and compressing, for what to prebuild)
            if (ms >= 15 && (__originalMethod.Name == "LoadImage" || __originalMethod.Name == "Compress"))
            {
                var tex = (__instance as Texture2D) ?? (__args != null && __args.Length > 0 ? __args[0] as Texture2D : null);
                if (tex) LoadTrace.Note("tex " + __originalMethod.Name + " «" + tex.name + "» " + tex.width + "x" + tex.height + " " + tex.format + " " + ms.ToString("F0") + " ms");
            }
        }
    }
}

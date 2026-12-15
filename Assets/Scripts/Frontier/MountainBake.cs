#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace NTO.Frontier
{
    [InitializeOnLoad]
    static class MountainBake
    {
        const string Main="Assets/Scenes/Main.unity";
        const string Stamp="NTO-Cliffs-v1";
        const string Cliff="5d005e4a4e9b98b4db4f2be304b66a8e";

        static MountainBake()
        {
            EditorSceneManager.sceneOpened += (scene,mode) => { if(scene.path==Main) EditorApplication.delayCall+=OnOpen; };
            EditorApplication.delayCall+=OnOpen;
        }

        // A reimport with a different FBX importer version may change the mesh local ID.
        static void VerifyDrone(string name)
        {
            string path="Assets/Prefabs/Frontier/"+name+".prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab || !prefab.TryGetComponent(out MeshFilter filter) || filter.sharedMesh) return;
            var mesh=AssetDatabase.LoadAllAssetsAtPath("Assets/Models/FrontierDrones/"+name+".fbx")
                .OfType<Mesh>().SingleOrDefault();
            if(!mesh) { Debug.LogError("NTO missing drone mesh: "+name); return; }
            using(var edit=new PrefabUtility.EditPrefabContentsScope(path))
                edit.prefabContentsRoot.GetComponent<MeshFilter>().sharedMesh=mesh;
        }

        static void OnOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            VerifyDrone("Miner");
            VerifyDrone("Courier");
            var scene=SceneManager.GetSceneByPath(Main);
            if (!scene.isLoaded || scene.isDirty || SceneManager.sceneCount!=1) return;
            var surface=Object.FindObjectOfType<NavMeshSurface>();
            if (!surface || !surface.navMeshData || AssetDatabase.GetLabels(surface.navMeshData).Contains(Stamp)) return;
            Bake();
        }

        [MenuItem("Tools/NTO/Bake mountain navigation")]
        public static void Bake()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Main || SceneManager.sceneCount!=1 || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Open Main alone in Edit Mode.");
            var surface=Object.FindObjectsOfType<NavMeshSurface>().Single();
            var terrain=Object.FindObjectsOfType<Terrain>().OrderByDescending(t=>t.terrainData.size.x*t.terrainData.size.z).First();
            var old=surface.navMeshData;
            if(!old || !AssetDatabase.Contains(old)) throw new System.InvalidOperationException("Missing saved surface data.");
            var settings=surface.GetBuildSettings();
            settings.agentSlope=38;
            settings.agentClimb=.4f;
            settings.minRegionArea=4;
            int blocked=NavMesh.GetAreaFromName("Not Walkable");
            var sources=new List<NavMeshBuildSource>();
            UnityEditor.AI.NavMeshBuilder.CollectSourcesInStage(null,surface.layerMask,NavMeshCollectGeometry.RenderMeshes,
                surface.defaultArea,false,new List<NavMeshBuildMarkup>(),false,scene,sources);
            string path=AssetDatabase.GUIDToAssetPath(Cliff);
            if(string.IsNullOrEmpty(path) || blocked<0 || !sources.Any(s=>s.shape==NavMeshBuildSourceShape.Terrain))
                throw new System.InvalidOperationException("Missing cliff mesh, terrain or area.");
            sources.RemoveAll(s=>s.component && (s.component.GetComponentInParent<NavMeshAgent>() ||
                s.component.GetComponentInParent<NavMeshObstacle>() || s.component.GetComponentInParent<Gameplay.Items.CollectableItem>()
                || s.component.GetComponentInParent<Camera>()));
            for(int i=0;i<sources.Count;i++)
            {
                var s=sources[i];
                if(s.shape!=NavMeshBuildSourceShape.Mesh || AssetDatabase.GetAssetPath(s.sourceObject)!=path) continue;
                s.area=blocked;
                sources[i]=s;
            }
            Physics.SyncTransforms();
            var origin=terrain.transform.position;
            var size=terrain.terrainData.size;
            var rocks=Object.FindObjectsOfType<MeshCollider>().Where(c=>c.enabled && c.sharedMesh &&
                AssetDatabase.GetAssetPath(c.sharedMesh)==path).ToArray();
            if (rocks.Length==0) throw new System.InvalidOperationException("No cliff colliders.");
            // Project the actual silhouettes, not the rectangular bounds of rotated rocks.
            const float step=.75f;
            var cells=new HashSet<Vector2Int>();
            foreach(var rock in rocks)
            {
                Bounds b=rock.bounds;
                int x0=Mathf.Max(0,Mathf.FloorToInt((b.min.x-origin.x)/step));
                int z0=Mathf.Max(0,Mathf.FloorToInt((b.min.z-origin.z)/step));
                int x1=Mathf.CeilToInt(Mathf.Min(size.x,b.max.x-origin.x)/step);
                int z1=Mathf.CeilToInt(Mathf.Min(size.z,b.max.z-origin.z)/step);
                for(int z=z0;z<z1;z++)
                for(int x=x0;x<x1;x++)
                {
                    var cell=new Vector2Int(x,z);
                    if(cells.Contains(cell)) continue;
                    var point=new Vector3(origin.x+(x+.5f)*step,b.max.y+1,origin.z+(z+.5f)*step);
                    if(rock.Raycast(new Ray(point,Vector3.down),out var hit,b.size.y+2) &&
                       hit.point.y>origin.y+terrain.SampleHeight(point)+.1f) cells.Add(cell);
                }
            }
            if(cells.Count==0) throw new System.InvalidOperationException("Empty mountain footprint.");
            var bounds=new Bounds(origin+size*.5f-surface.transform.position,size+new Vector3(4,100,4));
            foreach(var cell in cells)
            {
                if(cells.Contains(cell+Vector2Int.left)) continue;
                int width=1;
                while(cells.Contains(cell+Vector2Int.right*width)) width++;
                var center=origin+new Vector3((cell.x+width*.5f)*step,size.y*.5f,(cell.y+.5f)*step);
                sources.Add(new NavMeshBuildSource { shape=NavMeshBuildSourceShape.ModifierBox,area=blocked,
                    transform=Matrix4x4.Translate(center),size=new Vector3(step*width+.02f,size.y+100,step+.02f) });
            }
            var data=NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,surface.transform.position,surface.transform.rotation);
            if (!data) throw new System.InvalidOperationException("Bake failed.");
            surface.RemoveData();
            var backup=Object.Instantiate(old);
            try
            {
                var probe=NavMesh.AddNavMeshData(data,surface.transform.position,surface.transform.rotation);
                try
                {
                    if(!probe.valid || NavMesh.CalculateTriangulation().indices.Length<300)
                        throw new System.InvalidOperationException("Empty navigation after bake.");
                }
                finally { if(probe.valid) probe.Remove(); }
                data.name=old.name;
                EditorUtility.CopySerialized(data,old);
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssetIfDirty(old);
                AssetDatabase.SetLabels(old,AssetDatabase.GetLabels(old).Append(Stamp).Distinct().ToArray());
                Debug.Log($"NTO navigation baked: {rocks.Length} cliffs, {cells.Count} blocked cells.");
            }
            catch
            {
                EditorUtility.CopySerialized(backup,old);
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssetIfDirty(old);
                throw;
            }
            finally
            {
                surface.AddData();
                Object.DestroyImmediate(backup);
                Object.DestroyImmediate(data);
            }
        }
    }
}
#endif

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-50)]
public sealed class CourtNavigation : MonoBehaviour
{
    public Transform walkable;
    public CourtSluice waterworks;
    NavMeshDataInstance instance;
    NavMeshData data;

    void Start()
    {
        if (waterworks && waterworks.player)
        {
            waterworks.player.BuildCemetery(walkable);
            waterworks.BuildSewer();
        }
        Physics.SyncTransforms();
        var sources = new List<NavMeshBuildSource>();
        var geometry = new List<Collider>(walkable.GetComponentsInChildren<Collider>());
        if (waterworks) geometry.AddRange(waterworks.GetComponentsInChildren<Collider>());
        var bounds = new Bounds(walkable.position, Vector3.one);
        foreach (var collider in geometry)
        {
            if (!collider.enabled || collider.TryGetComponent<NavMeshObstacle>(out _)) continue;
            if (waterworks && waterworks.IsMovingGate(collider.transform)) continue;
            var source = new NavMeshBuildSource { transform = collider.transform.localToWorldMatrix };
            if (collider is BoxCollider box)
            {
                source.shape = NavMeshBuildSourceShape.Box;
                source.transform *= Matrix4x4.Translate(box.center);
                source.size = box.size;
            }
            else if (collider is MeshCollider mesh && mesh.sharedMesh)
            {
                source.shape = NavMeshBuildSourceShape.Mesh;
                source.sourceObject = mesh.sharedMesh;
            }
            else continue;
            sources.Add(source);
            bounds.Encapsulate(collider.bounds);
        }
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.overrideVoxelSize = true;
        settings.voxelSize = .09f;
        bounds.Expand(new Vector3(4, 8, 4));
        data = NavMeshBuilder.BuildNavMeshData(settings, sources,
            bounds,Vector3.zero,Quaternion.identity);
        if (data) instance = NavMesh.AddNavMeshData(data);
        if(waterworks && waterworks.player)waterworks.player.BuildPort(walkable);
    }
    void OnDestroy()
    {
        if(instance.valid) instance.Remove();
        if(data) Destroy(data);
    }
}

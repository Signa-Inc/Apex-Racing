using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Полупрозрачная копия машины. Едет по записи лучшего круга и ни с чем не сталкивается.
    public class GhostCar : MonoBehaviour
    {
        public Material material;

        private readonly List<GameObject> parts = new List<GameObject>();
        private Mesh builtFrom;

        // Копирует видимые детали машины, как они стоят сейчас.
        public void CopyShape(CarVisual car)
        {
            var body = car.GetComponentInChildren<MeshFilter>();
            if (body.sharedMesh == builtFrom) return;
            builtFrom = body.sharedMesh;
            foreach (GameObject part in parts) Destroy(part);
            parts.Clear();
            foreach (MeshFilter source in car.GetComponentsInChildren<MeshFilter>())
            {
                if (source.name.StartsWith("Windows") || source.name.StartsWith("Steering")) continue;
                var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(transform, false);
                part.transform.localPosition = car.transform.InverseTransformPoint(source.transform.position);
                part.transform.localRotation = Quaternion.Inverse(car.transform.rotation) * source.transform.rotation;
                part.transform.localScale = source.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var renderer = part.GetComponent<MeshRenderer>();
                var slots = new Material[source.sharedMesh.subMeshCount];
                for (int i = 0; i < slots.Length; i++) slots[i] = material;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                parts.Add(part);
            }
        }

        public void Show(TrackRecord record, float seconds)
        {
            bool visible = record != null && seconds >= 0f && seconds <= record.time;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible) return;
            record.PoseAt(seconds, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}

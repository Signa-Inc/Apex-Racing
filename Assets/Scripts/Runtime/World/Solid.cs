using UnityEngine;

namespace ApexRacing
{
    // Из чего сделан предмет. От этого зависят звук удара и осколки.
    public enum Matter { Stone, Metal, Wood, Plastic, Tin, Glass, Car, Soft }

    // Вешается на то, что не ломается: стены, ограждения, деревья. Без этого компонента предмет считается каменным.
    public class Solid : MonoBehaviour
    {
        public Matter matter = Matter.Stone;

        public static Matter Of(Collider collider, Vector3 point)
        {
            if (collider == null) return Matter.Stone;
            if (collider.attachedRigidbody != null && (collider.attachedRigidbody.TryGetComponent(out Vehicle _) || collider.attachedRigidbody.TryGetComponent(out TrafficCar _))) return Matter.Car;
            LooseProp prop = collider.GetComponentInParent<LooseProp>();
            if (prop != null) return prop.matter;
            Solid solid = collider.GetComponentInParent<Solid>();
            if (solid != null) return solid.matter;
            return collider is TerrainCollider ground ? InForest(ground, point) : Matter.Stone;
        }

        private static TerrainData known;
        private static TreeInstance[] trees;

        // Деревья и камни в лесу — часть земли: смотрим, что растёт ближе всего к месту удара.
        private static Matter InForest(TerrainCollider ground, Vector3 point)
        {
            TerrainData data = ground.terrainData;
            if (known != data)
            {
                known = data;
                trees = data.treeInstances;
            }
            Vector3 size = data.size, local = point - ground.transform.position;
            float best = 9f;
            int kind = -1;
            foreach (TreeInstance tree in trees)
            {
                float x = tree.position.x * size.x - local.x, z = tree.position.z * size.z - local.z, away = x * x + z * z;
                if (away >= best) continue;
                best = away;
                kind = tree.prototypeIndex;
            }
            return kind >= 0 && kind < Rally.TreeKinds ? Matter.Wood : Matter.Stone;
        }
    }
}

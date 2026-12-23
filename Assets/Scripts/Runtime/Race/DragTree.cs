using UnityEngine;

namespace ApexRacing
{
    // Светофор «ёлка» между дорожками: готовность, три жёлтых, зелёный и красный за фальстарт.
    public class DragTree : MonoBehaviour
    {
        public const int Stage = 0, Amber1 = 1, Amber2 = 2, Amber3 = 3, Green = 4, Red = 5, Bulbs = 6;

        public Renderer[] bulbs;            // сначала шесть ламп левой дорожки, потом правой
        public Material off, white, amber, green, red;

        public readonly bool[] lit = new bool[Bulbs * 2];

        public void Clear()
        {
            for (int i = 0; i < lit.Length; i++) lit[i] = false;
            Show();
        }

        public void Set(int lane, int bulb, bool on)
        {
            lit[lane * Bulbs + bulb] = on;
            Show();
        }

        // Какие лампы горят, одним числом: так их запоминает повтор.
        public int Mask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < lit.Length; i++) if (lit[i]) mask |= 1 << i;
                return mask;
            }
            set
            {
                if (value == Mask) return;
                for (int i = 0; i < lit.Length; i++) lit[i] = (value & 1 << i) != 0;
                Show();
            }
        }

        private void Show()
        {
            for (int i = 0; i < bulbs.Length; i++)
            {
                int kind = i % Bulbs;
                Material glow = kind == Stage ? white : kind == Green ? green : kind == Red ? red : amber;
                bulbs[i].sharedMaterial = lit[i] ? glow : off;
            }
        }
    }
}

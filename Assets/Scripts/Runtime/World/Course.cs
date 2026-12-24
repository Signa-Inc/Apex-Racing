using System;
using UnityEngine;

namespace ApexRacing
{
    // Трасса, где можно гоняться и ехать на время. Список собирает редактор вместе со сценой.
    [Serializable]
    public class Course
    {
        public string id, title, about;      // id входит в имя файла рекорда, поэтому не меняется
        public Area area;
        public TrackPath path;
        public Vector3 startLine;
        public GameObject barriers;          // ограждения, которые стоят только на время заезда
        public string outside = "выехать на траву";     // за что круг не засчитают

        public Vector3 StartLine => startLine;
        public bool Dirt => area == Area.Rally;
        public bool InCity => area == Area.City && !outskirts;
        public bool outskirts;               // начинается у города, но идёт за ним
        public float Length => path.points.Length * path.spacing;
    }
}

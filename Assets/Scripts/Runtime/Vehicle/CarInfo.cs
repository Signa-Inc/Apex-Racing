using System;
using UnityEngine;

namespace ApexRacing
{
    // Карточка машины: характеристики, готовые конфиги, цвет по умолчанию и чем она отличается в игре.
    public class CarInfo
    {
        public string id, title, facts;
        public string twin;                       // та же машина с другой моделью: чья физика, мотор и звук
        public string Kin => twin ?? id;
        public bool hyper;                        // в гонке встречается только с такими же
        public int number;                        // гоночный номер на табличке
        public string[] liveries;                  // null — у модели нет рисунка для наклеек
        public Vector3 eye;                        // глаза водителя, в координатах кузова; ноль — у модели нет салона
        public bool HasCockpit => eye != Vector3.zero;
        public Vector3 hood = new Vector3(0f, 1.12f, 0.75f);
        public Func<CarSpec> build;
        public Func<CarLook> look = () => new CarLook();
        public Func<CarSpec, CarSetup[]> presets;

        private CarSpec stock;
        private CarSetup[] ready;

        // Заводские параметры. Общий экземпляр: менять его нельзя, для изменений есть Copy.
        public CarSpec Stock => stock ??= build();
        public CarSetup[] Presets => ready ??= presets(Stock);
        public CarSetup FreshSetup() => new CarSetup { look = look() };
    }
}

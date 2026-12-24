using System;
using UnityEngine;

namespace ApexRacing
{
    // Все машины игры. Мощность, момент, база, колея, шины, передачи и масса взяты из каталогов.
    // Подобрано по похожим машинам и проверено разгоном и торможением: центр масс, инерция, жёсткости, аэродинамика.
    public static class CarLibrary
    {
        public const string RallyCar = "s1";

        public static readonly CarInfo[] All =
        {
            new CarInfo
            {
                id = "s15", number = 15, title = "Nissan Silvia S15", facts = "Задний привод, турбо 2.0", build = SilviaS15, presets = _ => SetupLibrary.Presets,
                liveries = CarLook.Liveries, eye = new Vector3(0.362f, 1.03f, -0.3f)
            },
            new CarInfo
            {
                id = "ae86", number = 86, title = "Toyota AE86 Trueno", facts = "Задний привод, гоночный 1.6 с горных дорог", build = TruenoAE86, presets = SetupLibrary.ForStreet,
                eye = new Vector3(0.38f, 0.98f, -0.24f), hood = new Vector3(0f, 1.1f, 0.7f),
                look = () => new CarLook { paint = new Color(0.86f, 0.86f, 0.85f), livery = 0, rims = new Color(0.62f, 0.63f, 0.65f), calipers = new Color(0.05f, 0.05f, 0.05f) }
            },
            new CarInfo
            {
                id = "rx7", number = 7, title = "Mazda RX-7 VeilSide", facts = "Задний привод, роторный битурбо 1.3", build = MazdaRX7, presets = SetupLibrary.ForStreet,
                eye = new Vector3(0.39f, 0.96f, -0.36f), hood = new Vector3(0f, 1.02f, 0.95f),
                look = () => new CarLook { paint = new Color(0.88f, 0.2f, 0.006f), livery = 0, rims = new Color(0.7f, 0.7f, 0.72f), calipers = new Color(0.55f, 0.03f, 0.02f) }
            },
            new CarInfo
            {
                id = "r34", number = 34, title = "Nissan Skyline GT-R R34", facts = "Полный привод, битурбо 2.6", build = SkylineR34, presets = SetupLibrary.ForSkyline,
                liveries = new[] { "Один цвет", "Полосы" }, eye = new Vector3(0.36f, 1.08f, -0.28f),
                look = () => new CarLook { paint = new Color(0.42f, 0.44f, 0.47f), second = new Color(0.004f, 0.045f, 0.28f), rims = new Color(0.75f, 0.75f, 0.76f) }
            },
            new CarInfo
            {
                id = "supra", number = 80, title = "Toyota Supra Mk4", facts = "Задний привод, битурбо 3.0", build = SupraMk4, presets = SetupLibrary.ForSupra,
                eye = new Vector3(-0.35f, 1.02f, -0.32f),
                look = () => new CarLook { paint = new Color(0.62f, 0.02f, 0.02f), livery = 0, rims = new Color(0.36f, 0.37f, 0.39f) }
            },
            new CarInfo
            {
                id = "r35", number = 35, title = "Nissan GT-R R35", facts = "Полный привод, битурбо V6 3.8", build = GtrR35, presets = SetupLibrary.ForAllWheel,
                eye = new Vector3(-0.37f, 1.09f, -0.3f), hood = new Vector3(0f, 1.14f, 0.9f),
                look = () => new CarLook { paint = new Color(0.1f, 0.018f, 0.26f), livery = 0, rims = new Color(0.72f, 0.73f, 0.75f), calipers = new Color(0.85f, 0.5f, 0.01f) }
            },
            new CarInfo
            {
                id = "m5e34", number = 5, title = "BMW M5 E34", facts = "Задний привод, атмосферный 3.8", build = BmwM5E34, presets = SetupLibrary.ForM5,
                eye = new Vector3(-0.36f, 1.1f, -0.2f), hood = new Vector3(0f, 1.16f, 0.75f),
                look = () => new CarLook { paint = new Color(0.015f, 0.06f, 0.2f), livery = 0, rims = new Color(0.75f, 0.75f, 0.76f), calipers = new Color(0.03f, 0.03f, 0.03f) }
            },
            new CarInfo
            {
                id = "m5f90", number = 90, title = "BMW M5 F90 Competition", facts = "Полный привод, битурбо V8 4.4", build = BmwM5F90, presets = SetupLibrary.ForAllWheel,
                eye = new Vector3(-0.4f, 1.12f, -0.2f), hood = new Vector3(0f, 1.22f, 1.0f),
                look = () => new CarLook { paint = new Color(0.012f, 0.06f, 0.3f), livery = 0, rims = new Color(0.12f, 0.12f, 0.125f), calipers = new Color(0.62f, 0.42f, 0.08f) }
            },
            new CarInfo
            {
                id = "vaz2107", number = 21, title = "ВАЗ-2107 «Боевая классика»", facts = "Задний привод, турбо 1.8 от соседа по гаражу", build = Vaz2107, presets = SetupLibrary.ForStreet,
                eye = new Vector3(-0.32f, 1.09f, -0.17f), hood = new Vector3(0f, 1.16f, 0.75f),
                look = () => new CarLook { paint = new Color(0.3f, 0.012f, 0.02f), livery = 0, rims = new Color(0.62f, 0.63f, 0.65f), calipers = new Color(0.1f, 0.1f, 0.1f) }
            },
            new CarInfo
            {
                id = "gt500", number = 50, title = "Ford Mustang Shelby GT500", facts = "Задний привод, компрессорный V8 5.2", build = ShelbyGT500, presets = SetupLibrary.ForRearWheel,
                eye = new Vector3(-0.36f, 1.09f, -0.36f), hood = new Vector3(0f, 1.2f, 0.95f),
                look = () => new CarLook { paint = new Color(0.8f, 0.14f, 0.006f), livery = 0, rims = new Color(0.07f, 0.07f, 0.075f), calipers = new Color(0.6f, 0.03f, 0.02f) }
            },
            new CarInfo
            {
                id = "p911", number = 91, title = "Porsche 911 Carrera 4S", facts = "Полный привод, мотор сзади, 3.8", build = Porsche911, presets = SetupLibrary.ForPorsche,
                hood = new Vector3(0f, 1.12f, 0.95f),
                look = () => new CarLook { paint = new Color(0.85f, 0.58f, 0.02f), livery = 0, rims = new Color(0.36f, 0.37f, 0.39f), calipers = new Color(0.55f, 0.03f, 0.02f) }
            },
            new CarInfo
            {
                id = "gt3", number = 99, title = "Porsche 911 GT3", facts = "Задний привод, атмосферный 4.0 до 9000", build = Porsche992GT3, presets = SetupLibrary.ForRearWheel,
                eye = new Vector3(-0.34f, 1.0f, -0.27f), hood = new Vector3(0f, 1.1f, 0.95f),
                look = () => new CarLook { paint = new Color(0.0f, 0.17f, 0.68f), livery = 0, rims = new Color(0.1f, 0.1f, 0.105f), calipers = new Color(0.8f, 0.55f, 0.01f) }
            },
            new CarInfo
            {
                id = "f40", number = 40, title = "Ferrari F40", facts = "Задний привод, битурбо V8 2.9", build = FerrariF40, presets = SetupLibrary.ForRearWheel,
                eye = new Vector3(-0.31f, 0.92f, 0.0f), hood = new Vector3(0f, 1.0f, 1.1f),
                look = () => new CarLook { paint = new Color(0.68f, 0.008f, 0.006f), livery = 0, rims = new Color(0.72f, 0.73f, 0.75f), calipers = new Color(0.1f, 0.1f, 0.1f) }
            },
            new CarInfo
            {
                id = RallyCar, number = 47, title = "Audi Sport quattro S1", facts = "Легенда группы B: полный привод, турбо 2.1", build = AudiS1, presets = SetupLibrary.ForAudi,
                hood = new Vector3(0f, 1.06f, 0.62f),
                look = () => new CarLook { paint = new Color(0.86f, 0.86f, 0.85f), livery = 0, finish = 0, rims = new Color(0.85f, 0.85f, 0.85f) }
            },
            new CarInfo
            {
                id = "vanta", hyper = true, number = 77, title = "Apex Vanta", facts = "Полный привод, гибрид V10 5.2. Её нет больше нигде", build = ApexVanta, presets = SetupLibrary.ForVanta,
                eye = new Vector3(-0.36f, 0.87f, -0.24f), hood = new Vector3(0f, 1.0f, 1.2f),
                look = () => new CarLook { paint = new Color(0.01f, 0.27f, 0.2f), livery = 0, rims = new Color(0.1f, 0.1f, 0.105f), calipers = new Color(0.85f, 0.2f, 0.008f) }
            },
            new CarInfo
            {
                id = "ronin", number = 24, title = "Apex Ronin", facts = "Задний привод, турбо 3.0. Создана для заноса", build = ApexRonin, presets = SetupLibrary.ForRearWheel,
                eye = new Vector3(-0.36f, 1.045f, -0.19f), hood = new Vector3(0f, 1.05f, 0.95f),
                look = () => new CarLook { paint = new Color(0.74f, 0.71f, 0.62f), livery = 0, rims = new Color(0.5f, 0.38f, 0.2f), calipers = new Color(0.85f, 0.2f, 0.008f) }
            },
            new CarInfo
            {
                id = "chiron", hyper = true, number = 16, title = "Bugatti Chiron", facts = "Полный привод, 4 турбины, W16 8.0", build = Chiron, presets = SetupLibrary.ForChiron,
                eye = new Vector3(-0.38f, 0.95f, -0.12f), hood = new Vector3(0f, 1.03f, 1.3f),
                look = () => new CarLook { paint = new Color(0.03f, 0.16f, 0.5f), livery = 0, rims = new Color(0.62f, 0.63f, 0.65f), calipers = new Color(0.02f, 0.2f, 0.62f) }
            },
            new CarInfo
            {
                id = "laferrari", hyper = true, number = 63, title = "Ferrari LaFerrari", facts = "Задний привод, гибрид V12 6.3", build = LaFerrari, presets = SetupLibrary.ForLaFerrari,
                eye = new Vector3(-0.325f, 0.87f, 0.02f), hood = new Vector3(0f, 0.95f, 1.3f),
                look = () => new CarLook { paint = new Color(0.6f, 0.008f, 0.006f), livery = 0, rims = new Color(0.7f, 0.7f, 0.72f), calipers = new Color(0.85f, 0.5f, 0.01f) }
            },
            new CarInfo
            {
                id = "revuelto", hyper = true, number = 65, title = "Lamborghini Revuelto", facts = "Полный привод, гибрид V12 6.5", build = Revuelto, presets = SetupLibrary.ForRevuelto,
                eye = new Vector3(-0.42f, 0.9f, 0.02f), hood = new Vector3(0f, 0.95f, 1.3f),
                look = () => new CarLook { paint = new Color(0.85f, 0.2f, 0.008f), livery = 0, rims = new Color(0.1f, 0.1f, 0.105f), calipers = new Color(0.85f, 0.2f, 0.008f) }
            },
            new CarInfo
            {
                id = "gemera", hyper = true, number = 8, title = "Koenigsegg Gemera", facts = "Полный привод, гибрид V8 5.0 битурбо", build = Gemera, presets = SetupLibrary.ForGemera,
                eye = new Vector3(-0.385f, 1f, 0.3f), hood = new Vector3(0f, 0.97f, 1.35f),
                look = () => new CarLook { paint = new Color(0.22f, 0.25f, 0.29f), livery = 0, rims = new Color(0.1f, 0.1f, 0.105f), calipers = new Color(0.85f, 0.5f, 0.01f) }
            },
            new CarInfo
            {
                id = "p1", hyper = true, number = 1, title = "McLaren P1", facts = "Задний привод, гибрид V8 3.8 битурбо", build = McLarenP1, presets = SetupLibrary.ForMcLarenP1,
                eye = new Vector3(-0.32f, 0.93f, 0.1f), hood = new Vector3(0f, 0.97f, 1.35f),
                look = () => new CarLook { paint = new Color(0.85f, 0.3f, 0.01f), livery = 0, rims = new Color(0.2f, 0.2f, 0.21f), calipers = new Color(0.85f, 0.3f, 0.01f) }
            },
            new CarInfo
            {
                id = "zonda", hyper = true, number = 12, title = "Pagani Zonda Revolucion", facts = "Задний привод, трековая, V12 6.0", build = ZondaRevolucion, presets = SetupLibrary.ForZondaRevolucion,
                eye = new Vector3(-0.29f, 0.92f, 0.05f), hood = new Vector3(0f, 0.94f, 1.3f),
                look = () => new CarLook { paint = new Color(0.02f, 0.021f, 0.024f), livery = 0, rims = new Color(0.36f, 0.37f, 0.39f), calipers = new Color(0.55f, 0.03f, 0.02f) }
            }
        };

        public static CarInfo Find(string id) => Array.Find(All, car => car.id == id) ?? All[0];

        // Nissan Silvia S15 Spec-R, заводская.
        // Из каталогов: 250 л.с. / 6400, 275 Н·м / 4800, база 2525 мм, колея 1470/1460 мм,
        // шины 205/55 R16, коробка 3.626–0.767, главная пара 3.692, снаряжённая масса 1250–1270 кг.
        // Подобрано по похожим машинам: центр масс, инерция, жёсткости, сцепление шин, аэродинамика.
        public static CarSpec SilviaS15()
        {
            var car = new CarSpec { displayName = "Nissan Silvia S15 Spec-R" };

            car.body.mass = 1335f; // 1260 кг и водитель
            car.body.frontWeight = 0.55f;
            car.body.centerOfMassHeight = 0.48f;
            car.body.wheelbase = 2.525f;
            car.body.inertia = new Vector3(1900f, 2100f, 460f);

            car.engine.curveRpm = new[] { 1000f, 2000f, 3000f, 3600f, 4200f, 4800f, 5600f, 6400f, 6900f, 7600f };
            car.engine.curveTorque = new[] { 125f, 175f, 236f, 258f, 270f, 275f, 275f, 274f, 250f, 205f };
            car.engine.idleRpm = 850f;
            car.engine.limiterRpm = 7500f;
            car.engine.inertia = 0.13f;
            car.engine.turboShare = 0.4f;

            car.gearbox.forwardRatios = new[] { 3.626f, 2.200f, 1.541f, 1.213f, 1.000f, 0.767f };
            car.gearbox.reverseRatio = 3.437f;
            car.gearbox.finalDrive = 3.692f;
            car.gearbox.shiftTime = 0.25f;
            car.gearbox.launchRpm = 4200f;

            car.driveline.frontShare = 0f;
            car.driveline.rearDiff = new DifferentialSpec { preload = 60f, accelLock = 0.35f, decelLock = 0.2f };

            car.front = new AxleSpec
            {
                track = 1.470f, springRate = 29000f, bumpDamping = 1900f, reboundDamping = 3300f,
                antiRollBar = 15000f, rollCenterHeight = 0.07f, camber = -0.8f, camberGain = -14f,
                toe = 0.05f, caster = 6.5f, tire = new TireSpec()
            };
            car.rear = new AxleSpec
            {
                track = 1.460f, springRate = 27000f, bumpDamping = 1800f, reboundDamping = 3100f,
                antiRollBar = 7000f, rollCenterHeight = 0.10f, camber = -1.3f, camberGain = -22f,
                toe = 0.12f, tire = new TireSpec()
            };
            return car;
        }

        // Nissan Skyline GT-R BNR34. В каталоге 280 л.с., на стендах у заводских машин около 330.
        // 392 Н·м / 4400, база 2665, колея 1480/1490, 245/40 R18, коробка Getrag, 1560 кг.
        public static CarSpec SkylineR34()
        {
            var car = new CarSpec { displayName = "Nissan Skyline GT-R R34" };
            car.body = new BodySpec { mass = 1635f, frontWeight = 0.56f, centerOfMassHeight = 0.49f, wheelbase = 2.665f, inertia = new Vector3(2500f, 2750f, 580f) };
            Engine(car, new[] { 1000f, 2000f, 3000f, 3600f, 4400f, 5200f, 6000f, 6800f, 7400f, 8000f },
                new[] { 160f, 235f, 330f, 375f, 392f, 385f, 372f, 341f, 300f, 245f }, 8000f, 0.16f, 0.45f);
            Gears(car, 3.545f, 0.25f, 5000f, 3.827f, 2.360f, 1.685f, 1.312f, 1.000f, 0.793f);
            car.driveline.frontShare = 0.3f;
            car.driveline.centerLock = 300f;
            car.driveline.frontDiff = new DifferentialSpec { preload = 10f };
            car.driveline.rearDiff = new DifferentialSpec { preload = 80f, accelLock = 0.4f, decelLock = 0.2f };
            car.front = Axle(1.480f, 43000f, 2600f, 4500f, 22000f, -1f, 0f, Tire(0.245f, 0.327f, 1.45f, 2));
            car.front.caster = 5f;
            car.rear = Axle(1.490f, 38000f, 2200f, 3800f, 12000f, -1.3f, 0.1f, Tire(0.245f, 0.327f, 1.45f, 2));
            return Finish(car, 7600f, 0.65f, 3400f, 0.74f);
        }

        // Toyota Supra RZ (JZA80), европейская: 330 л.с. / 5600, 441 Н·м / 4000–4800,
        // база 2550, колея 1520/1525, 235/45 и 255/40 R17, коробка V160, 1510 кг.
        public static CarSpec SupraMk4()
        {
            var car = new CarSpec { displayName = "Toyota Supra RZ" };
            car.body = new BodySpec { mass = 1585f, frontWeight = 0.53f, centerOfMassHeight = 0.47f, wheelbase = 2.55f, inertia = new Vector3(2300f, 2500f, 560f) };
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 4800f, 5600f, 6200f, 6800f },
                new[] { 200f, 310f, 390f, 441f, 440f, 414f, 360f, 290f }, 6800f, 0.17f, 0.45f);
            Gears(car, 3.266f, 0.27f, 3600f, 3.827f, 2.360f, 1.685f, 1.312f, 1.000f, 0.793f);
            car.driveline.rearDiff = new DifferentialSpec { preload = 50f, accelLock = 0.4f, decelLock = 0.2f };
            car.front = Axle(1.520f, 36000f, 2250f, 3900f, 19000f, -0.8f, 0.05f, Tire(0.235f, 0.331f, 1.35f, 2));
            car.front.caster = 4f;
            car.rear = Axle(1.525f, 33000f, 2050f, 3500f, 9000f, -1.4f, 0.15f, Tire(0.255f, 0.331f, 1.45f, 2));
            return Finish(car, 7000f, 0.65f, 3300f, 0.64f);
        }

        // BMW M5 E34 3.8: 340 л.с. / 6900, 400 Н·м / 4750, база 2761, колея 1474/1496,
        // 235/45 и 255/40 R17, шестиступенчатая коробка, 1650 кг.
        public static CarSpec BmwM5E34()
        {
            var car = new CarSpec { displayName = "BMW M5 E34 3.8" };
            car.body = new BodySpec { mass = 1725f, frontWeight = 0.53f, centerOfMassHeight = 0.52f, wheelbase = 2.761f, inertia = new Vector3(2850f, 3100f, 620f) };
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 4750f, 5500f, 6200f, 6900f, 7300f },
                new[] { 240f, 300f, 350f, 382f, 400f, 385f, 368f, 346f, 315f }, 7250f, 0.16f, 0f);
            Gears(car, 3.23f, 0.3f, 3800f, 4.23f, 2.52f, 1.66f, 1.22f, 1.00f, 0.83f);
            car.driveline.rearDiff = new DifferentialSpec { preload = 50f, accelLock = 0.25f, decelLock = 0.25f };
            car.front = Axle(1.474f, 36000f, 2350f, 4050f, 19000f, -0.8f, 0.05f, Tire(0.235f, 0.324f, 1.35f, 1));
            car.front.caster = 7f;
            car.rear = Axle(1.496f, 34000f, 2150f, 3700f, 9000f, -1.6f, 0.15f, Tire(0.255f, 0.324f, 1.45f, 1));
            return Finish(car, 7200f, 0.65f, 3500f, 0.67f);
        }

        // Porsche 911 Carrera 4S (991): 400 л.с. / 7400, 440 Н·м / 5600, база 2450, колея 1538/1552,
        // 245/35 и 305/30 R20, 1445 кг. Мотор за задней осью: спереди только 39% веса.
        public static CarSpec Porsche911()
        {
            var car = new CarSpec { displayName = "Porsche 911 Carrera 4S" };
            car.body = new BodySpec { mass = 1520f, frontWeight = 0.39f, centerOfMassHeight = 0.46f, wheelbase = 2.45f, inertia = new Vector3(2000f, 2200f, 520f) };
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 5600f, 6500f, 7400f, 7800f },
                new[] { 260f, 330f, 380f, 405f, 432f, 440f, 420f, 380f, 345f }, 7800f, 0.12f, 0f);
            Gears(car, 3.44f, 0.2f, 4200f, 3.91f, 2.29f, 1.65f, 1.30f, 1.08f, 0.88f);
            car.driveline.frontShare = 0.25f;
            car.driveline.centerLock = 250f;
            car.driveline.frontDiff = new DifferentialSpec { preload = 10f };
            car.driveline.rearDiff = new DifferentialSpec { preload = 60f, accelLock = 0.25f, decelLock = 0.3f };
            car.front = Axle(1.538f, 32000f, 1850f, 3200f, 22000f, -0.7f, 0.05f, Tire(0.245f, 0.335f, 1.4f, 2));
            car.front.caster = 8f;
            car.rear = Axle(1.552f, 50000f, 2800f, 4800f, 9000f, -1.6f, 0.2f, Tire(0.305f, 0.335f, 1.75f, 2));
            return Finish(car, 8400f, 0.56f, 3600f, 0.66f);
        }

        // --- Гиперкары ---
        // У настоящих семь–девять передач. Здесь шесть: с такой тягой лишние только дёргают коробку, а максималка та же.
        // Мощность гибридов — вместе с электромоторами.

        // Bugatti Chiron: 1500 л.с. / 6700, 1600 Н·м / 2000–6000, база 2711, 285/30 R20 и 355/25 R21, 1995 кг, 420 км/ч.
        public static CarSpec Chiron()
        {
            CarSpec car = Hyper("Bugatti Chiron", 2070f, 0.43f, 0.42f, 2.711f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 6700f, 7000f }, new[] { 760f, 1600f, 1600f, 1600f, 1600f, 1600f, 1572f, 1380f }, 6900f, 0.3f, 0.5f);
            Gears(car, 2.9f, 0.1f, 3400f, 2.95f, 1.98f, 1.47f, 1.17f, 0.95f, 0.775f);
            AllWheels(car, 0.38f);
            Corners(car, 1.723f, 1.658f, Tire(0.285f, 0.352f, 1.7f, 3), Tire(0.355f, 0.368f, 2.3f, 3), 0.3f, 0.5f);
            return Finish(car, 13500f, 0.6f, 5200f, 0.98f);
        }

        // Ferrari LaFerrari: 963 л.с. / 9000, 900 Н·м, база 2650, 265/30 R19 и 345/30 R20, 1585 кг, 350 км/ч.
        public static CarSpec LaFerrari()
        {
            CarSpec car = Hyper("Ferrari LaFerrari", 1660f, 0.41f, 0.4f, 2.65f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 6800f, 8000f, 9000f, 9300f }, new[] { 480f, 620f, 700f, 760f, 810f, 855f, 880f, 822f, 752f, 700f }, 9250f, 0.12f, 0f);
            Gears(car, 4.44f, 0.08f, 5000f, 2.95f, 2.05f, 1.57f, 1.24f, 0.99f, 0.78f);
            Corners(car, 1.711f, 1.64f, Tire(0.265f, 0.322f, 1.4f, 3), Tire(0.345f, 0.357f, 2.1f, 3), 0.35f, 0.7f);
            return Finish(car, 10500f, 0.6f, 4400f, 1.05f);
        }

        // Lamborghini Revuelto: 1015 л.с. / 9250, база 2779, 265/35 R20 и 345/30 R21, 1930 кг, 350 км/ч.
        public static CarSpec Revuelto()
        {
            CarSpec car = Hyper("Lamborghini Revuelto", 2000f, 0.44f, 0.42f, 2.779f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 6800f, 8000f, 9250f, 9500f }, new[] { 520f, 690f, 790f, 860f, 905f, 940f, 950f, 862f, 771f, 730f }, 9500f, 0.13f, 0f);
            Gears(car, 4.6f, 0.08f, 5000f, 2.95f, 2.06f, 1.58f, 1.26f, 1.01f, 0.8f);
            AllWheels(car, 0.32f);
            Corners(car, 1.79f, 1.747f, Tire(0.265f, 0.347f, 1.6f, 3), Tire(0.345f, 0.37f, 2.2f, 3), 0.3f, 0.5f);
            return Finish(car, 12000f, 0.6f, 4800f, 0.97f);
        }

        // Audi Sport quattro S1 (E2) группы B: 476 л.с. / 7500, 480 Н·м / 5500, база 2204, 1090 кг и двое в салоне, короткий раллийный ряд.
        // Подвеска с длинным ходом, межосевая блокировка, большое антикрыло. С завода готова к грунту.
        public static CarSpec AudiS1()
        {
            CarSpec car = Hyper("Audi Sport quattro S1", 1240f, 0.54f, 0.46f, 2.204f);
            car.body.inertia = new Vector3(1650f, 1900f, 430f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 5500f, 6500f, 7500f, 8000f, 8400f }, new[] { 170f, 235f, 340f, 430f, 474f, 480f, 470f, 446f, 405f, 350f }, 8200f, 0.1f, 0.5f);
            Gears(car, 4.6f, 0.08f, 5200f, 3.0f, 2.12f, 1.62f, 1.3f, 1.07f, 0.89f);
            AllWheels(car, 0.5f);
            Corners(car, 1.465f, 1.465f, Tire(0.225f, 0.305f, 1.2f, 3), Tire(0.225f, 0.305f, 1.2f, 3), 0.35f, 0.7f);
            foreach (AxleSpec axle in new[] { car.front, car.rear })
            {
                axle.springRate *= 0.85f;
                axle.bumpTravel = 0.17f;
                axle.rideHeightOffset = 0.03f;
            }
            car.steering.maxAngle = 54f;
            car.assists.stability = false;
            return Finish(car, 6400f, 0.6f, 4200f, 0.86f);
        }

        // Koenigsegg Gemera HV8: 2300 л.с. и 2750 Н·м вместе с электромотором, база 3000, 295/30 R21 и 317/30 R22, 1988 кг, 400 км/ч.
        public static CarSpec Gemera()
        {
            CarSpec car = Hyper("Koenigsegg Gemera HV8", 2060f, 0.47f, 0.42f, 3f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7800f, 8300f }, new[] { 1300f, 2300f, 2750f, 2750f, 2700f, 2550f, 2290f, 2071f, 1850f }, 8300f, 0.18f, 0.35f);
            Gears(car, 3.3f, 0.08f, 3400f, 2.95f, 2.02f, 1.52f, 1.21f, 1f, 0.876f);
            AllWheels(car, 0.48f);
            Corners(car, 1.708f, 1.693f, Tire(0.295f, 0.355f, 1.8f, 3), Tire(0.317f, 0.374f, 2.1f, 3), 0.3f, 0.55f);
            return Finish(car, 13000f, 0.6f, 5000f, 1.03f);
        }

        // McLaren P1: 916 л.с. / 7500, 900 Н·м / 4000, база 2670, 245/35 R19 и 315/30 R20, 1547 кг, 350 км/ч.
        public static CarSpec McLarenP1()
        {
            CarSpec car = Hyper("McLaren P1", 1620f, 0.42f, 0.4f, 2.67f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5500f, 6500f, 7500f, 8000f, 8300f }, new[] { 380f, 620f, 820f, 900f, 900f, 890f, 858f, 775f, 700f }, 8250f, 0.11f, 0.45f);
            Gears(car, 3.86f, 0.08f, 4200f, 2.95f, 2.03f, 1.55f, 1.22f, 0.97f, 0.777f);
            Corners(car, 1.653f, 1.6f, Tire(0.245f, 0.327f, 1.35f, 3), Tire(0.315f, 0.348f, 1.9f, 3), 0.55f, 1.05f);
            return Finish(car, 10200f, 0.6f, 4200f, 1.0f);
        }

        // Pagani Zonda Revolucion: 800 л.с. / 8000, 730 Н·м / 6300, база 2730, гоночные 255 и 335, 1070 кг, 350 км/ч.
        public static CarSpec ZondaRevolucion()
        {
            CarSpec car = Hyper("Pagani Zonda Revolucion", 1200f, 0.46f, 0.38f, 2.73f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6300f, 7000f, 8000f, 8400f }, new[] { 350f, 480f, 570f, 640f, 690f, 730f, 725f, 702f, 650f }, 8300f, 0.1f, 0f);
            Gears(car, 3.76f, 0.05f, 4600f, 2.95f, 2.07f, 1.6f, 1.28f, 1.04f, 0.83f);
            Corners(car, 1.684f, 1.652f, Tire(0.255f, 0.33f, 1.3f, 3), Tire(0.335f, 0.354f, 1.9f, 3), 0.75f, 1.3f);
            return Finish(car, 8600f, 0.6f, 3600f, 0.9f);
        }

        // --- Шестой круг ---

        // Toyota AE86 с гоночным 4A-GE группы A: 240 л.с. / 9000, база 2400, 960 кг с водителем. Лёгкая и крутильная.
        public static CarSpec TruenoAE86()
        {
            CarSpec car = Hyper("Toyota AE86 Trueno", 1010f, 0.53f, 0.46f, 2.4f);
            Engine(car, new[] { 1000f, 2500f, 4000f, 5500f, 6500f, 7500f, 8500f, 9000f, 9400f }, new[] { 95f, 128f, 158f, 186f, 200f, 205f, 198f, 189f, 172f }, 9300f, 0.07f, 0f);
            Gears(car, 5.1f, 0.14f, 6200f, 3.2f, 2.1f, 1.55f, 1.21f, 1f, 0.85f);
            Corners(car, 1.432f, 1.432f, Tire(0.205f, 0.302f, 0.95f, 2), Tire(0.205f, 0.302f, 0.95f, 2), 0.05f, 0.1f);
            return Finish(car, 4700f, 0.62f, 2600f, 0.62f);
        }

        // Mazda RX-7 FD с обвесом VeilSide Fortune: роторный 13B-REW, 360 л.с. / 7300, база 2425, 255 и 305, 1330 кг.
        public static CarSpec MazdaRX7()
        {
            CarSpec car = Hyper("Mazda RX-7 VeilSide", 1400f, 0.5f, 0.44f, 2.425f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7300f, 8000f, 8500f }, new[] { 135f, 210f, 300f, 365f, 400f, 392f, 346f, 300f, 250f }, 8400f, 0.09f, 0.45f);
            Gears(car, 4.75f, 0.18f, 5200f, 3.2f, 2.05f, 1.5f, 1.17f, 0.95f, 0.78f);
            Corners(car, 1.526f, 1.59f, Tire(0.255f, 0.329f, 1.35f, 2), Tire(0.305f, 0.35f, 1.7f, 2), 0.12f, 0.25f);
            return Finish(car, 7000f, 0.62f, 3500f, 0.7f);
        }

        // Nissan GT-R R35, слегка доработанный: 600 л.с. / 6800, 680 Н·м, база 2780, 1740 кг.
        public static CarSpec GtrR35()
        {
            CarSpec car = Hyper("Nissan GT-R R35", 1815f, 0.53f, 0.46f, 2.78f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 3600f, 4500f, 5800f, 6800f, 7100f }, new[] { 280f, 430f, 620f, 680f, 680f, 680f, 620f, 540f }, 7100f, 0.15f, 0.45f);
            Gears(car, 3.78f, 0.12f, 4000f, 3.3f, 2.2f, 1.6f, 1.25f, 1f, 0.8f);
            AllWheels(car, 0.35f);
            Corners(car, 1.594f, 1.6f, Tire(0.265f, 0.355f, 1.7f, 2), Tire(0.295f, 0.355f, 1.95f, 2), 0.2f, 0.4f);
            return Finish(car, 9800f, 0.62f, 4600f, 0.82f);
        }

        // BMW M5 F90 Competition: 625 л.с. / 6000, 750 Н·м / 1800–5800, база 2982, 275 и 285, 1865 кг.
        public static CarSpec BmwM5F90()
        {
            CarSpec car = Hyper("BMW M5 F90 Competition", 1945f, 0.54f, 0.49f, 2.982f);
            Engine(car, new[] { 1000f, 1800f, 3000f, 4500f, 5800f, 6300f, 7000f, 7200f }, new[] { 400f, 750f, 750f, 750f, 750f, 705f, 610f, 520f }, 7150f, 0.18f, 0.45f);
            Gears(car, 3.78f, 0.13f, 3400f, 3.1f, 2.06f, 1.52f, 1.19f, 0.96f, 0.78f);
            AllWheels(car, 0.32f);
            Corners(car, 1.615f, 1.583f, Tire(0.275f, 0.35f, 1.65f, 2), Tire(0.285f, 0.35f, 1.75f, 2), 0.05f, 0.12f);
            return Finish(car, 10400f, 0.62f, 4800f, 0.79f);
        }

        // ВАЗ-2107 для зимнего дрифта: 1.8 с турбиной, 260 л.с. / 6500, база 2424, 1050 кг. С завода было 72.
        public static CarSpec Vaz2107()
        {
            CarSpec car = Hyper("ВАЗ-2107 «Боевая классика»", 1110f, 0.54f, 0.5f, 2.424f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 3800f, 4800f, 5800f, 6500f, 7200f, 7600f }, new[] { 110f, 165f, 270f, 325f, 328f, 310f, 281f, 235f, 195f }, 7500f, 0.1f, 0.5f);
            Gears(car, 4.4f, 0.2f, 5000f, 3.2f, 2.08f, 1.52f, 1.18f, 0.97f, 0.82f);
            Corners(car, 1.39f, 1.382f, Tire(0.205f, 0.292f, 0.95f, 2), Tire(0.215f, 0.292f, 1f, 2), 0f, 0.02f);
            return Finish(car, 5000f, 0.62f, 2800f, 0.72f);
        }

        // Ford Mustang Shelby GT500: 771 л.с. / 7300, 847 Н·м / 5000, база 2720, 305 и 315, 1890 кг.
        public static CarSpec ShelbyGT500()
        {
            CarSpec car = Hyper("Ford Mustang Shelby GT500", 1960f, 0.53f, 0.5f, 2.72f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7300f, 7500f }, new[] { 520f, 690f, 770f, 825f, 847f, 820f, 742f, 690f }, 7550f, 0.17f, 0f);
            Gears(car, 3.9f, 0.1f, 3000f, 3f, 2.02f, 1.5f, 1.18f, 0.96f, 0.79f);
            Corners(car, 1.661f, 1.604f, Tire(0.305f, 0.351f, 1.75f, 3), Tire(0.325f, 0.351f, 1.9f, 3), 0.12f, 0.25f);
            return Finish(car, 10600f, 0.62f, 4800f, 0.84f);
        }

        // Porsche 911 GT3 (992): 510 л.с. / 8400, 470 Н·м / 6100, база 2457, 255 и 315, 1435 кг. Крутится до 9000.
        public static CarSpec Porsche992GT3()
        {
            CarSpec car = Hyper("Porsche 911 GT3", 1510f, 0.39f, 0.43f, 2.457f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6100f, 7200f, 8400f, 9000f }, new[] { 260f, 330f, 385f, 420f, 448f, 470f, 458f, 426f, 385f }, 9050f, 0.09f, 0f);
            Gears(car, 4.6f, 0.08f, 5200f, 3f, 2.05f, 1.55f, 1.23f, 1f, 0.82f);
            Corners(car, 1.58f, 1.546f, Tire(0.255f, 0.345f, 1.45f, 3), Tire(0.315f, 0.366f, 1.95f, 3), 0.35f, 0.65f);
            return Finish(car, 9000f, 0.56f, 4000f, 0.78f);
        }

        // Ferrari F40: 478 л.с. / 7000, 577 Н·м / 4000, база 2450, 245 и 335, 1235 кг, 324 км/ч. Без электроники и без жалости.
        public static CarSpec FerrariF40()
        {
            CarSpec car = Hyper("Ferrari F40", 1310f, 0.42f, 0.42f, 2.45f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7700f }, new[] { 230f, 310f, 460f, 577f, 565f, 535f, 480f, 390f }, 7700f, 0.1f, 0.5f);
            Gears(car, 3.7f, 0.16f, 4400f, 3f, 2f, 1.48f, 1.17f, 0.95f, 0.78f);
            Corners(car, 1.588f, 1.598f, Tire(0.245f, 0.315f, 1.3f, 2), Tire(0.335f, 0.335f, 1.9f, 2), 0.25f, 0.45f);
            return Finish(car, 8000f, 0.58f, 3900f, 0.66f);
        }

        // Apex Vanta — машина самой игры. V10 5.2 и два электромотора: 1180 л.с., база 2700, 265 и 335, 1420 кг.
        public static CarSpec ApexVanta()
        {
            CarSpec car = Hyper("Apex Vanta", 1500f, 0.45f, 0.39f, 2.7f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7200f, 8600f, 9200f }, new[] { 720f, 900f, 990f, 1040f, 1070f, 1085f, 1060f, 964f, 850f }, 9200f, 0.1f, 0f);
            Gears(car, 4.25f, 0.06f, 4200f, 2.95f, 2.05f, 1.57f, 1.24f, 0.99f, 0.79f);
            AllWheels(car, 0.47f);
            Corners(car, 1.64f, 1.6f, Tire(0.265f, 0.362f, 1.5f, 3), Tire(0.335f, 0.373f, 2f, 3), 0.45f, 0.85f);
            return Finish(car, 10400f, 0.6f, 4300f, 1.0f);
        }

        // Apex Ronin — вторая машина самой игры, для заноса. Рядная «шестёрка» 3.0 с турбиной: 600 л.с., база 2560, 255 и 285, 1180 кг.
        public static CarSpec ApexRonin()
        {
            CarSpec car = Hyper("Apex Ronin", 1180f, 0.52f, 0.43f, 2.56f);
            Engine(car, new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f, 8200f }, new[] { 220f, 330f, 510f, 620f, 640f, 630f, 595f, 555f, 450f }, 8200f, 0.11f, 0.45f);
            Gears(car, 3.7f, 0.12f, 4200f, 2.9f, 1.95f, 1.45f, 1.15f, 0.94f, 0.78f);
            Corners(car, 1.58f, 1.57f, Tire(0.255f, 0.322f, 1.25f, 2), Tire(0.285f, 0.332f, 1.5f, 2), 0.18f, 0.32f);
            return Finish(car, 7200f, 0.62f, 4800f, 0.8f);
        }

        // --- Сборка ---

        private static CarSpec Hyper(string name, float mass, float front, float height, float wheelbase) => new CarSpec
        {
            displayName = name,
            body = new BodySpec
            {
                mass = mass, frontWeight = front, centerOfMassHeight = height, wheelbase = wheelbase,
                inertia = new Vector3(0.185f, 0.2f, 0f) * (mass * wheelbase * wheelbase) + Vector3.forward * (mass * 0.34f)
            }
        };

        private static void AllWheels(CarSpec car, float frontShare)
        {
            car.driveline.frontShare = frontShare;
            car.driveline.centerLock = 400f;
            car.driveline.frontDiff = new DifferentialSpec { preload = 20f };
        }

        // Жёсткость считаем от веса на колесе: кузов качается примерно два раза в секунду, как у настоящих машин этого класса.
        private static void Corners(CarSpec car, float frontTrack, float rearTrack, TireSpec front, TireSpec rear, float frontDown, float rearDown)
        {
            AxleSpec Make(float load, float track, float bar, float camber, float toe, TireSpec tire)
            {
                tire.nominalLoad *= tire.width / 0.235f;      // широкая шина рассчитана на больший вес
                float spring = load * 140f, critical = 2f * Mathf.Sqrt(spring * load);
                return Axle(track, spring, critical * 0.32f, critical * 0.55f, bar, camber, toe, tire);
            }
            float half = car.body.mass * 0.5f;
            car.front = Make(half * car.body.frontWeight, frontTrack, car.body.mass * 14f, -1f, 0.03f, front);
            car.front.caster = 8f;
            car.rear = Make(half * (1f - car.body.frontWeight), rearTrack, car.body.mass * 6.5f, -1.6f, 0.2f, rear);
            car.driveline.rearDiff = new DifferentialSpec { preload = 80f, accelLock = 0.35f, decelLock = 0.3f };
            car.aero.frontDownforceArea = frontDown;
            car.aero.rearDownforceArea = rearDown;
        }

        private static void Engine(CarSpec car, float[] rpm, float[] torque, float limiter, float inertia, float turbo)
        {
            car.engine.curveRpm = rpm;
            car.engine.curveTorque = torque;
            car.engine.limiterRpm = limiter;
            car.engine.idleRpm = 850f;
            car.engine.inertia = inertia;
            car.engine.turboShare = turbo;
        }

        private static void Gears(CarSpec car, float final, float shift, float launch, params float[] ratios)
        {
            car.gearbox.forwardRatios = ratios;
            car.gearbox.finalDrive = final;
            car.gearbox.reverseRatio = ratios[0] * 0.92f;
            car.gearbox.shiftTime = shift;
            car.gearbox.launchRpm = launch;
        }

        private static AxleSpec Axle(float track, float spring, float bump, float rebound, float bar, float camber, float toe, TireSpec tire) => new AxleSpec
        {
            track = track, springRate = spring, bumpDamping = bump, reboundDamping = rebound, antiRollBar = bar,
            camber = camber, camberGain = -18f, toe = toe, tire = tire
        };

        private static TireSpec Tire(float width, float radius, float inertia, int compound) =>
            new TireSpec { width = width, radius = radius, inertia = inertia, compound = compound };

        private static CarSpec Finish(CarSpec car, float brakes, float bias, float handbrake, float drag)
        {
            car.brakes = new BrakeSpec { maxTorque = brakes, frontBias = bias, handbrakeTorque = handbrake };
            car.aero.dragArea = drag;
            TuningCatalog.Finish(car, car.Copy()); // свойства состава резины
            return car;
        }
    }
}

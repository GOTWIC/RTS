using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>The picture behind the main menu: a large station, a fleet passing by and drifting rocks.</summary>
    public sealed class MenuScene : MonoBehaviour
    {
        private struct Ship
        {
            public UnitType Type;
            public Vector3 Offset;
            public int Fleet;
            public float Phase;
        }

        private static readonly Bounds World = new Bounds(Vector3.zero, Vector3.one * 1e4f);
        private const float Loop = 900f;

        private readonly Ship[] ships = new Ship[26];
        private InstancedDrawer drawer;
        private Particles particles;
        private Planets planets;
        private ModelSet models;
        private Camera cam;
        private float time;

        public Camera Camera => cam;

        private void Awake()
        {
            models = Resources.Load<ModelSet>("ModelSet");
            drawer = new InstancedDrawer { LodBias = 4f };
            particles = new Particles();
            planets = new Planets();
            planets.Add(Planets.Kind.Ringed, new Vector3(-150f, -950f, 3300f), 620f, Quaternion.Euler(-24f, 0f, 16f), 0.7f, 40f);
            planets.Add(Planets.Kind.Moon, new Vector3(1150f, -230f, 3000f), 95f, Quaternion.Euler(10f, 30f, 0f), 0.6f, 120f);
            cam = SpaceLighting.CreateCamera(transform);
            cam.nearClipPlane = 1f;
            SpaceLighting.Apply(transform);
            // Nothing is hidden here
            Shader.SetGlobalVector("_RtsFog", Vector4.zero);

            var random = new SimRandom(12, 4);
            for (int i = 0; i < ships.Length; i++)
            {
                int fleet = i < 14 ? 0 : 1, place = fleet == 0 ? i : i - 14;
                UnitType type = place == 0 ? UnitType.Conqueror : place < 4 ? UnitType.Frigate : place < 5 ? UnitType.Support : UnitType.Fighter;
                float side = place % 2 == 0 ? 1f : -1f, row = (place + 1) / 2;
                ships[i] = new Ship
                {
                    Type = type, Fleet = fleet, Phase = random.NextFloat() * 6f,
                    Offset = new Vector3(side * row * 13f, random.Range(-7f, 7f), -row * 12f + random.Range(-4f, 4f))
                };
            }
        }

        private void OnDestroy()
        {
            particles.Dispose();
            planets.Dispose();
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            time += dt;

            // The station stands right of the menu; the camera sways slowly around it
            float angle = Mathf.Sin(time * 0.035f) * 14f - 24f;
            Quaternion turn = Quaternion.Euler(15f + Mathf.Sin(time * 0.05f) * 3f, angle, 0f);
            cam.transform.SetPositionAndRotation(turn * new Vector3(-34f, 4f, -128f), turn);

            drawer.Begin(cam);
            particles.Begin();
            Color blue = TeamColors.For(1), red = TeamColors.For(2);
            var whole = new Vector3(0f, 1f, 0f);
            Model station = models.Station(3, 1);
            if (station != null) { drawer.Add(station, Vector3.zero, Quaternion.Euler(0f, time * 0.5f, 0f), 1f, blue, whole, 0f, time); }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + time * 0.5f;
                Model turret = models.Turret((TurretType)(i % 3), 1);
                if (turret != null) { drawer.Add(turret, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 52f), Quaternion.Euler(0f, a, 0f), 1f, blue, whole, a + Mathf.Sin(time * 0.2f + i) * 40f, time); }
            }

            foreach (Ship ship in ships) { DrawShip(ship, ship.Fleet == 0 ? blue : red); }

            for (int i = 0; i < 26 && models.Asteroids.Designs.Length > 0; i++)
            {
                uint hash = (uint)(i + 3) * 2654435761u;
                float a = (hash >> 8 & 1023) / 1023f * 150f - 50f, far = 260f + (hash >> 18 & 255) * 1.6f;
                Vector3 place = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, ((hash >> 4 & 255) / 255f - 0.6f) * 150f, far);
                Model rock = models.Asteroids.For((int)(hash >> 12 & 255));
                drawer.Add(rock, place, Quaternion.Euler(hash & 255, time * ((hash >> 20 & 15) - 7f) * 0.25f, 0f), (5f + (hash >> 24 & 31)) / Mathf.Max(0.01f, rock.Radius), Color.black, whole, 0f, 0f);
            }
            drawer.Draw(World);
            planets.Draw(time);
            particles.UpdateAndDraw(dt, World);
        }

        private void DrawShip(in Ship ship, Color team)
        {
            // Two fleets on long curves: one close in front of the station, one far behind it
            float speed = ship.Fleet == 0 ? 9f : 14f;
            float along = Mathf.Repeat(time * speed + (ship.Fleet == 0 ? 400f : 250f), Loop) - Loop * 0.5f;
            Quaternion heading = ship.Fleet == 0 ? Quaternion.Euler(0f, 74f, 0f) : Quaternion.Euler(0f, -68f, 0f);
            Vector3 lane = ship.Fleet == 0 ? new Vector3(20f, 26f, 85f) : new Vector3(60f, 48f, 240f);
            var sway = new Vector3(Mathf.Sin(time * 0.3f + ship.Phase) * 1.5f, Mathf.Sin(time * 0.23f + ship.Phase * 2f) * 1.2f, 0f);
            Vector3 place = lane + heading * (ship.Offset + sway + Vector3.forward * along);
            Quaternion turn = heading * Quaternion.Euler(0f, 0f, Mathf.Sin(time * 0.3f + ship.Phase) * -4f);
            Model model = models.Unit((int)ship.Type, ship.Fleet + 1);
            if (model == null) { return; }
            drawer.Add(model, place, turn, 1f, team, new Vector3(0f, 1f, 0f), 0f, time);
            UnitLayout.Flames(particles, model, (int)ship.Type, place, turn, 0.8f, ship.Phase / 6f);
        }
    }
}

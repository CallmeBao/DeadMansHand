using UnityEngine;

namespace DeadMansHand
{
    /// <summary>
    /// Top-down physics: 100 reference pixels = 1 world unit. Presentation reads
    /// PixelPosition/Angle; it never drives the dynamic body during a throw.
    /// </summary>
    public sealed class SparePhysics : MonoBehaviour
    {
        public const float PixelsPerUnit = 100f;
        public const float TrayWidth = 200f;
        public const float TrayHeight = 110f;
        public const float CardWidth = 38f;
        public const float CardHeight = 54f;

        [Range(80f, 400f)] public float impulsePixels = 210f;
        public Vector2 PixelPosition { get { return body ? body.position * PixelsPerUnit : Vector2.zero; } }
        public float Angle { get { return body ? body.rotation : 0f; } }
        public float SpeedPixels { get { return body ? body.linearVelocity.magnitude * PixelsPerUnit : 0f; } }
        public int CollisionCount { get; private set; }
        public bool Active { get; private set; }
        public bool FellBack { get; private set; }

        Rigidbody2D body;
        GameObject physicsRoot;
        BoxCollider2D[] walls;
        PhysicsMaterial2D material;
        bool wallsEnabled = true;
        bool fallback;
        float elapsed;
        float settledFor;

        public bool WallsEnabled
        {
            get { return wallsEnabled; }
            set
            {
                wallsEnabled = value;
                if (walls != null)
                    foreach (var wall in walls) if (wall) wall.enabled = value;
            }
        }

        void Awake() { EnsureSetup(); }

        void EnsureSetup()
        {
            if (body) return;
            physicsRoot = new GameObject("Spare card physics (100 px per unit)");
            physicsRoot.transform.SetParent(transform, false);
            material = new PhysicsMaterial2D("Spare card: bounce 0.15")
            {
                friction = 0.1f,
                bounciness = 0.15f
            };
            walls = new BoxCollider2D[4];
            walls[0] = MakeWall("Left wall", new Vector2(-103f, 0f), new Vector2(6f, 122f));
            walls[1] = MakeWall("Right wall", new Vector2(103f, 0f), new Vector2(6f, 122f));
            walls[2] = MakeWall("Top wall", new Vector2(0f, 58f), new Vector2(200f, 6f));
            walls[3] = MakeWall("Bottom wall", new Vector2(0f, -58f), new Vector2(200f, 6f));
            WallsEnabled = wallsEnabled;

            var card = new GameObject("Face-down spare body");
            card.transform.SetParent(physicsRoot.transform, false);
            body = card.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.mass = 1f;
            body.linearDamping = 2f;
            body.angularDamping = 4f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = card.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(CardWidth, CardHeight) / PixelsPerUnit;
            collider.sharedMaterial = material;
            card.AddComponent<SpareContact>().Owner = this;
            body.simulated = false;
        }

        BoxCollider2D MakeWall(string name, Vector2 center, Vector2 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(physicsRoot.transform, false);
            wall.transform.position = center / PixelsPerUnit;
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = size / PixelsPerUnit;
            collider.sharedMaterial = material;
            return collider;
        }

        public void Launch(bool useFallback = true)
        {
            EnsureSetup();
            body.simulated = false;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            // This start reaches the right wall before timeout with damping 2.
            body.position = new Vector2(-10f, 0f) / PixelsPerUnit;
            body.rotation = 0f;
            elapsed = 0f;
            settledFor = 0f;
            CollisionCount = 0;
            FellBack = false;
            fallback = useFallback;
            Active = true;
            body.simulated = true;
            body.WakeUp();
            body.AddForce(Vector2.right * (Mathf.Clamp(impulsePixels, 0f, 500f) / PixelsPerUnit), ForceMode2D.Impulse);
            body.angularVelocity = 0.8f * Mathf.Rad2Deg;
        }

        void FixedUpdate() { UpdateLifetime(Time.fixedDeltaTime); }

        public void UpdateLifetime(float deltaTime)
        {
            if (!Active || !body) return;
            elapsed += deltaTime;
            bool resting = SpeedPixels < 5f && Mathf.Abs(body.angularVelocity) < 0.05f * Mathf.Rad2Deg;
            settledFor = resting ? settledFor + deltaTime : 0f;
            if (settledFor >= 0.25f)
            {
                Stop();
            }
            else if (fallback && elapsed >= 1.5f)
            {
                Stop();
                // Only after simulation stops, place the visual in a safe rest pose.
                body.position = new Vector2(40f, 0f) / PixelsPerUnit;
                body.rotation = 0f;
                FellBack = true;
                Debug.Log("Spare presentation fallback after 1.5 s; deal data unchanged.");
            }
        }

        public void Stop()
        {
            Active = false;
            if (!body) return;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = false;
        }

        public void NotifyCollision()
        {
            if (Active) CollisionCount++;
        }

        void OnDisable() { Stop(); }
        void OnDestroy()
        {
            if (material)
            {
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }
    }

    public sealed class SpareContact : MonoBehaviour
    {
        public SparePhysics Owner;
        void OnCollisionEnter2D(Collision2D collision)
        {
            if (Owner) Owner.NotifyCollision();
        }
    }
}

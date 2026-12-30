using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The reload: the free hand takes the empty magazine out and drops it, fetches a full one from the belt, pushes it
    /// in and works the bolt. Every gun does it its own way, see ReloadKind. The times are shares of the whole
    /// reload, so quick guns are simply handled quicker.
    /// </summary>
    public sealed partial class YetiModel
    {
        /// <summary>The moment the bullets are in the gun.</summary>
        public const float LoadedAt = 0.72f;
        const float ReachesMagazine = 0.2f, DropsMagazine = 0.31f, TakesFull = 0.46f, AtTheGun = 0.62f, ReachesBolt = 0.81f, PullsBolt = 0.87f;
        const float OpensAt = 0.08f, OpenFrom = 0.18f, ClosesAt = 0.78f, ClosedAt = 0.86f;
        /// <summary>The belt, seen from the feet.</summary>
        static readonly Vector3 Belt = new Vector3(-0.24f, 0.95f, 0.06f);

        /// <summary>One loose part of a gun that is drawn by itself during a reload.</summary>
        struct Loose
        {
            public Transform place;
            public MeshFilter shape;
            public MeshRenderer look;

            public void Show(Mesh mesh, Material paint, bool on)
            {
                on &= mesh != null;
                if (place.gameObject.activeSelf != on) place.gameObject.SetActive(on);
                if (!on) return;
                shape.sharedMesh = mesh;
                look.sharedMaterial = paint;
            }
        }

        MeshFilter gunShape;
        Loose magazine, swing;
        /// <summary>0 at the start of a reload and 1 at its end. Below zero nothing is reloaded.</summary>
        float reload = -1f;
        bool mine;
        Vector3 lastPalm;
        Vector3 palmSpeed;

        public bool IsReloading => reload >= 0f;
        public float ReloadProgress => reload;

        public void Reload(bool isPlayer)
        {
            if (held == null || down) return;
            EndReload();
            reload = 0f;
            mine = isPlayer;
            if (gunShape == null) gunShape = gun.GetComponent<MeshFilter>();
        }

        /// <summary>Puts the gun together again, however far the hands were.</summary>
        void EndReload()
        {
            if (reload < 0f) return;
            reload = -1f;
            if (held.frame != null && gunShape.sharedMesh == held.frame) gunShape.sharedMesh = held.mesh;
            if (magazine.place != null) magazine.Show(null, null, false);
            if (swing.place != null) swing.Show(null, null, false);
        }

        /// <summary>Moves the clock on. Also runs off screen, so that everything is right when the fighter comes into view.</summary>
        void TickReload(float dt)
        {
            if (reload < 0f) return;
            float before = reload;
            reload += dt / held.reloadTime;
            bool Passed(float moment) => before < moment && reload >= moment;
            Vector3 at = gun.position;
            if (Passed(DropsMagazine)) { DropEmpty(); Sounds.Handle(Sound.MagOut, at, mine); }
            if (Passed(LoadedAt)) Sounds.Handle(Sound.MagIn, at, mine);
            if (Passed(held.reload == ReloadKind.Magazine ? PullsBolt : ClosesAt)) Sounds.Handle(Sound.Bolt, at, mine);
            if (reload >= 1f) EndReload();
            else RaiseGun();
        }

        /// <summary>0 before it opens, 1 while it is open.</summary>
        float Open => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(OpensAt, OpenFrom, reload)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ClosesAt, ClosedAt, reload)));

        /// <summary>How the whole gun is turned while the hands work on it, so that the open side points at the free hand.</summary>
        Quaternion WorkTurn
        {
            get
            {
                if (reload < 0f) return Quaternion.identity;
                float work = Mathf.SmoothStep(0f, 1f, reload / 0.14f) * (1f - Mathf.SmoothStep(0f, 1f, (reload - 0.86f) / 0.14f));
                // The gun gives way a little when the magazine goes in and when the bolt is pulled.
                float push = Bump(LoadedAt, 0.05f) * -7f + Bump(PullsBolt, 0.05f) * 5f;
                return Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(held.workTurn), work) * Quaternion.Euler(push, 0f, 0f);
            }
        }

        float Bump(float moment, float wide)
        {
            float x = 1f - Mathf.Abs(reload - moment) / wide;
            return x > 0f ? x * x * (3f - 2f * x) : 0f;
        }

        /// <summary>After the gun and the right hand are in place: moves the left hand, the magazine and the open part.</summary>
        void WorkOnGun()
        {
            if (reload < 0f || held.reload == ReloadKind.None) return;
            if (magazine.place == null)
            {
                magazine = MakeLoose("Magazine");
                swing = MakeLoose("Open Part");
            }
            Quaternion turn = gun.rotation, body = facing.rotation;
            Vector3 home = gun.position;

            // The barrel or the drum opens.
            float open = Open;
            Quaternion swung = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(held.swingTurn), open);
            Vector3 shift = held.swingShift * open;
            Vector3 Swung(Vector3 p) => held.swingPivot + shift + swung * (p - held.swingPivot);
            bool apart = held.frame != null && reload < 1f;
            if (apart && gunShape.sharedMesh != held.frame) gunShape.sharedMesh = held.frame;
            swing.Show(held.swing, held.material, apart && held.swing != null);
            if (held.swing != null) swing.place.SetPositionAndRotation(home + turn * Swung(Vector3.zero), turn * swung);

            // The way of the hand, from stop to stop. Each stop moves along with the gun or the body.
            Vector3 support = held.shouldered ? leftHand.position + leftHand.rotation * new Vector3(0f, PalmFromWrist, 0.03f) : home + turn * new Vector3(-0.04f, -0.04f, 0.02f);
            Quaternion supportTurn = leftHand.rotation;
            Vector3 seat = held.reload == ReloadKind.Magazine ? held.partAt : Swung(held.partAt);
            Vector3 outside = seat + (held.reload == ReloadKind.Magazine ? held.partWay : swung * held.partWay);
            Vector3 seatAt = home + turn * seat, outAt = home + turn * outside;
            Vector3 belt = facing.position + body * Belt;
            Vector3 bolt = home + turn * held.bolt, pulled = bolt - turn * Vector3.forward * 0.11f;
            bool hasBolt = held.reload == ReloadKind.Magazine;

            Vector3 palm;
            if (reload < ReachesMagazine) palm = Go(support, seatAt, 0.05f, ReachesMagazine);
            else if (reload < DropsMagazine) palm = Go(seatAt, outAt, ReachesMagazine + 0.03f, DropsMagazine);
            else if (reload < TakesFull) palm = Go(outAt, belt, DropsMagazine, TakesFull);
            else if (reload < AtTheGun) palm = Go(belt, outAt, TakesFull, AtTheGun);
            else if (reload < LoadedAt + 0.02f) palm = Go(outAt, seatAt, AtTheGun, LoadedAt);
            else if (hasBolt && reload < ReachesBolt) palm = Go(seatAt, bolt, LoadedAt + 0.02f, ReachesBolt);
            else if (hasBolt && reload < PullsBolt) palm = Go(bolt, pulled, ReachesBolt, PullsBolt);
            else palm = Go(hasBolt ? pulled : seatAt, support, hasBolt ? PullsBolt : ClosesAt, 0.98f);
            // Straight lines would go through the gun, so the hand swings out to the side on its long ways.
            palm += body * Vector3.left * (0.07f * (Bump(0.12f, 0.08f) + Bump(0.39f, 0.08f) + Bump(0.54f, 0.08f)));

            Vector3 right = turn * Vector3.right, front = turn * Vector3.forward, top = turn * Vector3.up;
            // Fingers up along the magazine with the palm against it. On the bolt they point across the gun.
            Quaternion grab = Quaternion.LookRotation((right + top * 0.5f).normalized, front * 0.7f + top);
            float away = Mathf.SmoothStep(0f, 1f, reload / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (reload - 0.86f) / 0.12f));
            Reach(leftHand, palm, Quaternion.Slerp(supportTurn, grab, away), body * new Vector3(-0.7f, -1f, -0.1f));
            // Where the hand really got to, which is a little less far when the arm is too short.
            palm = leftHand.position + leftHand.rotation * new Vector3(0f, PalmFromWrist, 0.03f);
            if (Time.deltaTime > 0f) palmSpeed = Vector3.Lerp(palmSpeed, (palm - lastPalm) / Time.deltaTime, 0.5f);
            lastPalm = palm;

            bool inHand = reload >= ReachesMagazine && reload < DropsMagazine || reload >= TakesFull && reload < LoadedAt;
            bool inGun = reload < ReachesMagazine || reload >= LoadedAt;
            // Shells and single grenades cannot be seen inside a closed gun.
            if (held.reload != ReloadKind.Magazine) { inGun = false; inHand &= reload >= TakesFull; }
            magazine.Show(held.part, held.partPaint != null ? held.partPaint : held.material, inHand || inGun);
            if (inGun) magazine.place.SetPositionAndRotation(home, turn);
            else if (inHand)
            {
                // Always turned like the gun, so it fits exactly when it goes in.
                float fit = reload < DropsMagazine ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TakesFull, AtTheGun, reload));
                Quaternion how = Quaternion.Slerp(body * Quaternion.Euler(50f, 20f, 0f), held.reload == ReloadKind.Magazine ? turn : turn * swung, fit);
                magazine.place.SetPositionAndRotation(palm - how * held.partAt, how);
            }
        }

        Vector3 Go(Vector3 from, Vector3 to, float begin, float end) => Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, end, reload)));

        /// <summary>The empty magazine, or the empty shells, really fall into the snow.</summary>
        void DropEmpty()
        {
            if (!look.isVisible) return;
            Vector3 run = velocity, side = facing.right;
            if (held.reload == ReloadKind.Magazine)
            {
                if (magazine.place == null || held.part == null) return;
                LooseThings.Throw(held.part, held.material, magazine.place.position, magazine.place.rotation,
                    run * 0.8f + Vector3.ClampMagnitude(palmSpeed, 2f) * 0.6f - side * 0.5f, Random.insideUnitSphere * 6f, 5f);
                return;
            }
            Vector3 from = gun.TransformPoint(held.partAt);
            for (int i = 0; i < held.shells; i++)
                LooseThings.Throw(held.shell, held.partPaint, from + Random.insideUnitSphere * 0.05f, Random.rotation,
                    run * 0.8f + Vector3.up * Random.Range(0.6f, 1.6f) - side * Random.Range(0.3f, 1.1f) - facing.forward * 0.5f, Random.insideUnitSphere * 14f, 4f);
        }

        Loose MakeLoose(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(gun.parent, false);
            var loose = new Loose { place = go.transform, shape = go.AddComponent<MeshFilter>(), look = go.AddComponent<MeshRenderer>() };
            loose.look.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return loose;
        }
    }
}

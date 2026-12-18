using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

// Draw at canvas resolution. No textures, material copies or runtime asset searches.
internal sealed class JournalArt : MaskableGraphic {
    private string motif = "";
    internal static JournalArt Add(RectTransform host, string motif) {
        var art = host.gameObject.AddComponent<JournalArt>();
        art.motif = motif;
        art.color = MenuPalette.Text;
        art.raycastTarget = false;
        return art;
    }

    internal void SetChecked(bool enabledState) {
        motif = enabledState ? "Check" : "Empty";
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        var area = rectTransform.rect;
        var center = area.center;
        float scale = Mathf.Min(area.width / 320f, area.height / 100f);
        if (scale <= 0) return;

        void Stroke(Vector2 a, Vector2 b, float width, Color tint) {
            var n = Vector2.Perpendicular((b - a).normalized) * (scale * width * .5f);
            int i = mesh.currentVertCount;
            mesh.AddVert(center + a * scale + n, tint, Vector2.zero);
            mesh.AddVert(center + b * scale + n, tint, Vector2.zero);
            mesh.AddVert(center + b * scale - n, tint, Vector2.zero);
            mesh.AddVert(center + a * scale - n, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
        void Curve(Vector2 a, Vector2 control, Vector2 b, float width, Color tint) {
            Vector2 prev = a;
            for (int i = 1; i <= 32; i++) {
                float t = i / 32f;
                var next = Vector2.Lerp(Vector2.Lerp(a, control, t), Vector2.Lerp(control, b, t), t);
                Stroke(prev, next, width * (.18f + Mathf.Sin(t * Mathf.PI)), tint);
                prev = next;
            }
        }
        var gold = MenuPalette.Accent;
        var silk = MenuPalette.Text;
        var red = new Color(.92f, .31f, .35f);
        if (motif is "Check" or "Empty") {
            for (int side = -1; side <= 1; side += 2) {
                Stroke(new(0,88), new(88*side,0), 6, gold);
                Stroke(new(0,-88), new(88*side,0), 6, gold);
            }
            if (motif == "Empty") return;
            Stroke(new(-64, 0), new(-15, -44), 15, silk);
            Stroke(new(-15, -44), new(62, 51), 15, silk);
            return;
        }
        for (int side = -1; side <= 1; side += 2) {
            float x = side;
            Curve(new(57*x, 0), new(93*x, 10), new(159*x, 0), 1.6f, gold);
            Curve(new(62*x, 0), new(90*x, -20), new(109*x, 3), 2, gold);
            Curve(new(70*x, 0), new(85*x, 29), new(97*x, 4), 2, silk);
            Curve(new(70*x, 0), new(84*x, 17), new(88*x, 4), 2, gold);
            if (motif == "Crown") {
                Curve(new(0, -20), new(53*x, 0), new(35*x, 36), 4, silk);
                Curve(new(0, -20), new(41*x, 5), new(12*x, 23), 3, gold);
                Curve(new(0, -20), new(60*x, -30), new(65*x, 13), 2, gold);
                continue;
            }
            Curve(new(0,-46), new(72*x,-12), new(31*x,35), 2, gold);
            Curve(new(0,46), new(70*x,15), new(32*x,-31), 1, silk);
        }
        switch (motif) {
            case "Crown": Stroke(new(0,-11),new(0,14),4,red); break;
            case "Jumps": case "Jump inputs":
                Curve(new(-34,-20),new(0,74),new(34,-20),4,silk);
                Curve(new(-24,-22),new(0,49),new(26,-15),3,red); break;
            case "Pogos":
                Curve(new(-30,28),new(-12,-2),new(8,-22),5,red);
                Curve(new(8,-22),new(18,14),new(32,20),4,silk);
                Stroke(new(-16,-23),new(23,-23),2,gold); break;
            case "Sawtooth Circlet":
                for (int i = 0; i < 12; i++) {
                    float t = i * Mathf.PI / 6;
                    var v = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                    Curve(v*17, v*32, v*28 + Vector2.Perpendicular(v)*14, 4, silk);
                }
                break;
            case "Dashes":
                for (int i = -1; i <= 1; i++)
                    Curve(new(-34,i*12-9),new(4,i*14),new(36,i*8+8),4,i == 0 ? red : silk);
                break;
            case "Clawline":
                Curve(new(-34,-20),new(25,-26),new(26,24),3,silk);
                Stroke(new(26,24),new(8,10),4,red); break;
            default:
                Curve(new(-36,-8),new(0,32),new(30,10),4,red);
                Curve(new(30,10),new(48,-8),new(-24,-14),3,red);
                Stroke(new(-30,-26),new(24,23),4,silk);
                Stroke(new(-24,-8),new(-10,-23),3,gold); break;
        }
    }
}

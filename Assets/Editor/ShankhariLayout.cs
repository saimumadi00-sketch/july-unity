using UnityEngine;
using static ArenaSliceBuilder;

public static class ShankhariLayout
{
    public static readonly Vector3[] Spawns =
    {
        new Vector3(-17, 0, 17), new Vector3(17, 0, 17),
        new Vector3(-17, 0, -17), new Vector3(17, 0, -17)
    };

    public static void Build(Transform arena, Material paint, Material shops, Material river)
    {
        for (int i = 0; i < 4; i++)
        {
            var turn = Quaternion.Euler(0, i * 90, 0);
            var outward = turn * Vector3.forward;
            Front(arena, shops, outward * 19.2f, turn, 40);
            var wires = Model("Wires", arena, paint, outward * 19.5f);
            wires.localRotation = turn;
            Box(wires, new Vector3(0, 5.79f, .25f), new Vector3(40, 11.58f, .5f));
            foreach (int x in new[] { -18, -6, 6, 18 })
                Box(wires, new Vector3(x, 3.4f, -.54f), new Vector3(.2f, 6.8f, .2f));
            foreach (float x in new[] { -15, -10, 1.9f, 11, 17 })
                Box(wires, new Vector3(x + .54f, .27f, -.25f), new Vector3(1.6f, .54f, .5f));
        }

        // Stagger the four corners around the courtyard, leaving a continuous outer lane.
        foreach (int s in new[] { -1, 1 })
        {
            Row(arena, shops, new Vector3(9.5f, 0, 8.5f) * s, 11, 13);
            Row(arena, shops, new Vector3(-9.25f, 0, 10.5f) * s, 11.5f, 9);
        }

        Vendor(arena, paint, "Tea", -2.2f, 7.5f, 12);
        Vendor(arena, paint, "Rickshaw", 2.5f, 12, 67);
        Vendor(arena, paint, "Tea", 9, -4.6f, 0);
        Vendor(arena, paint, "Rickshaw", 13, .8f, -15);
        Vendor(arena, paint, "Rickshaw", -7, 3.8f, 24);
        Vendor(arena, paint, "Tea", -13, -.7f, 180);
        Vendor(arena, paint, "Rickshaw", -2.6f, -8, -72);
        Vendor(arena, paint, "Tea", 2.2f, -14, 188);
    }

    static void Row(Transform arena, Material shops, Vector3 center, float width, float depth)
    {
        Box(arena, center + Vector3.up * 5.79f, new Vector3(width, 11.58f, depth));
        for (int i = 0; i < 4; i++)
        {
            var turn = Quaternion.Euler(0, i * 90, 0);
            bool end = i % 2 == 0;
            var inset = Vector3.forward * ((end ? depth : width) * .5f - .3f);
            Front(arena, shops, center - turn * inset, turn, end ? width : depth);
        }
    }

    static void Front(Transform arena, Material shops, Vector3 position, Quaternion turn, float width)
    {
        var street = width > 20;
        var front = Model(street ? "Market" : (position.x > 0 ? "Arcade" : "Shops"), arena, shops, position);
        front.localRotation = turn;
        // Ground fronts start at local Z +0.64. Half depth keeps the returns inside each corner.
        front.localScale = new Vector3(width / (street ? 46 : 11), 1, .5f);
    }

    static void Vendor(Transform arena, Material paint, string model, float x, float z, float yaw)
    {
        var prop = Model(model, arena, paint, new Vector3(x, 1.5f, z));
        prop.localRotation = Quaternion.Euler(0, yaw, 0);
        var size = model == "Tea" ? new Vector3(1.96f, 2.6f, 1.8f) : new Vector3(2.15f, 2.1f, 1.08f);
        Box(prop, Vector3.up * (size.y * .5f - 1.5f), size);
    }

    static void Box(Transform parent, Vector3 center, Vector3 size)
    {
        var box = parent.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }
}

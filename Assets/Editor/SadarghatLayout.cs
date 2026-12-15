using UnityEngine;
using static ArenaSliceBuilder;

public static class SadarghatLayout
{
    public static readonly Vector3[] Spawns =
    {
        new Vector3(-16, 0, 16), new Vector3(16, 0, 16),
        new Vector3(-16, 0, -16), new Vector3(16, 0, -16),
        new Vector3(0, 0, 17), new Vector3(0, 0, -17)
    };

    public static void Build(Transform arena, Material paint, Material shops, Material river)
    {
        void Solid(Transform part, Vector3 center, Vector3 size)
        {
            var box = part.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        var north = Vector3.forward * 20;
        Model("Ghat", arena, river, north);
        var quay = Model("Quay", arena, paint, north);
        Solid(quay, new Vector3(0, .47f, 0), new Vector3(40, .94f, .14f));
        for (int i = 1; i <= 3; i++)
        {
            var turn = Quaternion.Euler(0, 90 * i, 0);
            var edge = turn * north;
            Model("Market", arena, shops, edge).localRotation = turn;
            var wires = Model("Wires", arena, paint, edge);
            wires.localRotation = turn;
            foreach (int x in new[] { -18, -6, 6, 18 })
                Solid(wires, new Vector3(x, 3.4f, -.54f), new Vector3(.16f, 6.8f, .16f));
            foreach (float x in new[] { -15, -10, 1.9f, 11, 17 })
                Solid(wires, new Vector3(x + .54f, .27f, -.25f), new Vector3(1.61f, .54f, .5f));
        }

        void Stand(string model, float x, float z, float yaw)
        {
            var part = Model(model, arena, paint, new Vector3(x, 1.5f, z));
            part.localRotation = Quaternion.Euler(0, yaw, 0);
            bool tea = model == "Tea";
            Solid(part, Vector3.down * (tea ? .17f : .43f),
                tea ? new Vector3(2, 2.66f, 1.8f) : new Vector3(2.16f, 2.14f, 1.1f));
        }

        Stand("Tea", -14, 5, -90);
        Stand("Tea", -14, 7.5f, -90);
        Stand("Tea", 14, -5, 90);
        Stand("Tea", 14, -7.5f, 90);
        Stand("Tea", -6, -12, 180);
        Stand("Rickshaw", -7, -4, 25);
        Stand("Rickshaw", -11, -6, 25);
        Stand("Rickshaw", 6, 4, -65);
        Stand("Rickshaw", 12, 8, -65);
        Stand("Rickshaw", 5, -12, 155);

        var dark = Mat("Timber", new Color32(93, 63, 47, 255));
        var oak = Mat("Oak", new Color32(151, 103, 68, 255));
        foreach (int x in new[] { -5, 9 })
        {
            for (int j = 0; j < 12; j++)
                Block("Landing plank", arena.gameObject, new Vector3(x, 0, 19.7f - j * .5f),
                    new Vector3(4, .08f, .48f), j % 3 == 0 ? dark : oak);
            for (int j = 0; j < 3; j++)
            {
                var center = new Vector3(x, .64f + j / 2 * 1.2f, 15 + j % 2 * 1.46f);
                var freight = Model("Freight", arena, paint, center);
                Solid(freight, Vector3.zero, new Vector3(2.4f, 1.2f, 1.44f));
            }
        }
    }
}

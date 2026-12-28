using System.Numerics;
using System.Text;

namespace Wortoles.Infrastructure.Tests;

/// <summary>Writes a 3D model (HMD) of one triangle the way the game's are: the real ones are not ours to commit.</summary>
internal static class FakeModel
{
    /// <summary>
    /// A triangle facing the viewer around the place where the head's middle is, with a head joint at rest at <paramref name="joint"/>.
    /// <paramref name="move"/> puts its corners elsewhere. With <paramref name="extras"/> the file also has all that the reader has to skip.
    /// </summary>
    public static byte[] Triangle(string material, string texture, Vector3 joint = default, Func<Vector3, Vector3>? move = null, bool extras = false)
    {
        using MemoryStream file = new();
        using BinaryWriter w = new(file);
        void Name(string? name)
        {
            w.Write((byte)(name is null ? 255 : name.Length));
            w.Write(Encoding.UTF8.GetBytes(name ?? string.Empty));
        }

        void Floats(params float[] values) => values.ToList().ForEach(w.Write);

        void Properties(params byte[] properties)
        {
            w.Write((byte)properties.Length);
            w.Write(properties);
        }

        void Count(int count)
        {
            w.Write(extras ? (byte)255 : (byte)count);
            if (extras)
            {
                w.Write(count); // the long form, for more than 254
            }
        }

        w.Write("HMD\u0006"u8);
        w.Write(0); // where the data starts, filled below
        Properties(extras ? [0] : []);
        if (extras)
        {
            Floats(60); // the camera's angle
        }

        w.Write(1); // geometries
        Properties();
        w.Write(3);
        w.Write((byte)11);
        w.Write((byte)4);
        foreach (string input in new[] { "position", "normal", "tangent", "uv" })
        {
            Name(input);
            w.Write((byte)3);
        }

        w.Write(0);
        Count(1);
        w.Write(3);
        w.Write(3 * 11 * 4);
        Floats(new float[6]);
        w.Write(1); // materials
        Properties(extras ? [2] : []);
        Name(material);
        Name(texture);
        w.Write((short)0);
        Floats(0);
        if (extras)
        {
            Name("specular.png");
            Name("normals.png");
        }

        w.Write(extras ? 3 : 1); // models
        if (extras)
        {
            Model("Group", 0);
            Mesh();
        }

        Mesh();
        int data = (int)file.Position;
        foreach (Vector3 corner in new Vector3[] { new(-0.1f, 0, 0), new(0.1f, 0, 0), new(0, 0.2f, 0) })
        {
            Vector3 at = move?.Invoke(corner) ?? corner;
            Floats(at.X, at.Y, at.Z, 0, 0, 1, 0, 0, 0, 0.5f, 0.5f);
        }

        new ushort[] { 0, 1, 2 }.ToList().ForEach(w.Write);
        file.Position = 4;
        w.Write(data);
        return file.ToArray();

        void Model(string name, int geometry, params byte[] properties)
        {
            Properties(properties);
            Name(name);
            w.Write(0);
            Name(null);
            Floats(0, 0, 0, 0, 0, 0, 1, 1, 1);
            w.Write(geometry);
        }

        void Mesh()
        {
            Model("Head", 1, extras ? [4, 5, 6] : []);
            Count(1);
            w.Write(0);
            Name("Skin");
            Properties();
            w.Write((ushort)(extras ? 2 : 1)); // joints
            Properties();
            Name("JNT_HeadJ");
            w.Write((ushort)0);
            Floats(new float[6]);
            w.Write((ushort)1);
            Floats(-joint.X, -joint.Y, -joint.Z, 0, 0, 0); // from the model to the joint
            if (extras)
            {
                Properties();
                Name("JNT_Still");
                w.Write((ushort)0x8000); // with a scale
                Floats(0, 0, 0, 0, 0, 0, 1, 1, 1);
                w.Write((ushort)0);
            }

            w.Write((byte)(extras ? 1 : 0)); // splits
            if (extras)
            {
                w.Write((byte)0);
                w.Write((byte)2);
                w.Write(0); // two joints
                w.Write(2); // levels of detail
                Floats(1, 2);
                Floats(1); // a collider
                w.Write(1); // colliders
                Floats(1);
            }
        }
    }
}
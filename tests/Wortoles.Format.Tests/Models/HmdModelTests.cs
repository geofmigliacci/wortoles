using System.Numerics;
using System.Text;

using Wortoles.Format.Models;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.Format.Tests.Models;

public class HmdModelTests
{
    [Fact]
    public void Read_GivesTheMesh_AndTheJointAtRest()
    {
        HmdModel model = HmdModel.Read(FakeModel.Triangle("Skin", "skin.png", new Vector3(1, 2, 3)));

        HmdMesh mesh = model.Meshes.Should().ContainSingle().Subject;
        mesh.Positions.Should().Equal(new Vector3(-0.1f, 0, 0), new Vector3(0.1f, 0, 0), new Vector3(0, 0.2f, 0));
        mesh.Normals.Should().AllBeEquivalentTo(Vector3.UnitZ);
        mesh.Uvs.Should().AllBeEquivalentTo(new Vector2(0.5f));
        HmdPart part = mesh.Parts.Should().ContainSingle().Subject;
        (part.Material, part.Texture).Should().Be(("Skin", "skin.png"));
        part.Triangles.Should().Equal(0, 1, 2);
        model.FindJoint("JNT_HeadJ")!.Value.Translation.Should().Be(new Vector3(1, 2, 3));
        model.FindJoint("JNT_Tail").Should().BeNull();
    }

    /// <summary>The second mesh is only read right when everything in the first was skipped to the byte.</summary>
    [Fact]
    public void Read_SkipsWhatIsNotDrawn()
    {
        HmdMesh plain = HmdModel.Read(FakeModel.Triangle("Skin", "skin.png")).Meshes[0];

        HmdModel model = HmdModel.Read(FakeModel.Triangle("Skin", "skin.png", extras: true));

        model.Meshes.Should().HaveCount(2, "a group has no mesh").And.AllSatisfy(m => m.Should().BeEquivalentTo(plain));
        model.FindJoint("JNT_HeadJ").Should().NotBeNull();
        model.FindJoint("JNT_Still").Should().BeNull("no vertex moves with it");
    }

    [Fact]
    public void Read_RefusesAnotherVersion_OrLayout()
    {
        byte[] newer = FakeModel.Triangle("Skin", "skin.png");
        newer[3]++;
        byte[] other = FakeModel.Triangle("Skin", "skin.png");
        other[Encoding.Latin1.GetString(other).IndexOf("tangent", StringComparison.Ordinal)]++;

        foreach (byte[] file in new[] { [], newer, other })
        {
            FluentActions.Invoking(() => HmdModel.Read(file)).Should().Throw<InvalidDataException>();
        }
    }
}
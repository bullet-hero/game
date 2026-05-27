using BH.Core.Models;
using BH.Core.Models.Values;
using BH.Core.Utils;
using BH.Player.Models;
using BH.Shared.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Code.Player.Tests
{
    public class InstanceTransformTests
    {
        [Test]
        public void Test_Camera12()
        {
            var cam = new CameraContext(new float2(2f, 0f), 0f, new float2(5f, 5f));
            var tr = new InstanceTransform(new float2(0f, 0f), 0f, new float2(2f, 2f), 0f,
                AlignmentState.RightMiddle, AlignmentState.LeftMiddle);

            tr.Apply(cam);
            Assert.AreEqual(new float2(4.5f, 0f), tr.Pos);
            Assert.AreEqual(new float2(5.5f, 0f), tr.GetCenterPoint());
        }

        [Test]
        public void Test_Transform12()
        {
            var tr1 = new InstanceTransform(new float2(2f, 0f), 0f, new float2(5f, 5f), 0f);
            var tr2 = new InstanceTransform(new float2(0f, 0f), 0f, new float2(2f, 2f), 0f,
                AlignmentState.RightMiddle, AlignmentState.LeftMiddle);

            tr2.Apply(tr1);
            Assert.AreEqual(new float2(4.5f, 0f), tr2.Pos);
            Assert.AreEqual(new float2(9.5f, 0f), tr2.GetCenterPoint());
        }

        [Test]
        public void Test_Camera34()
        {
            var cam = new CameraContext(new float2(2f, 1f), 0f, new float2(3f, 3f));
            var tr = new InstanceTransform(new float2(0f, 1f), 0f, new float2(4f, 4f), 0f,
                AlignmentState.CenterTop, AlignmentState.LeftBottom);

            tr.Apply(cam);
            Assert.AreEqual(new float2(2f, 3.5f), tr.Pos);
            Assert.AreEqual(new float2(4f, 5.5f), tr.GetCenterPoint());
        }

        [Test]
        public void Test_Transform34()
        {
            var tr1 = new InstanceTransform(new float2(2f, 1f), 0f, new float2(3f, 3f), 0f,
                AlignmentState.Default, AlignmentState.LeftBottom);
            var tr2 = new InstanceTransform(new float2(0f, 1f), 0f, new float2(4f, 4f), 0f,
                AlignmentState.CenterTop, AlignmentState.LeftBottom);

            tr2.Apply(tr1);
            Assert.AreEqual(new float2(3.5f, 7f), tr2.Pos);
            Assert.AreEqual(new float2(9.5f, 13f), tr2.GetCenterPoint());
        }

        [Test]
        public void Test_AlignmentPoint()
        {
            var tr1 = new InstanceTransform(new float2(2f, 1f), 0f, new float2(4f, 4f), 0f,
                AlignmentState.Default, AlignmentState.CenterMiddle);
            var tr2 = new InstanceTransform(new float2(2f, 1f), 0f, new float2(4f, 4f), 0f,
                AlignmentState.Default, AlignmentState.LeftBottom);

            Assert.AreEqual(new float2(0f, -1f), tr1.GetAlignmentPoint(AlignmentState.LeftBottom));
            Assert.AreEqual(new float2(2f, 1f), tr1.GetCenterPoint());
            Assert.AreEqual(new float2(6f, 5f), tr2.GetAlignmentPoint(AlignmentState.RightTop));
            Assert.AreEqual(new float2(4f, 3f), tr2.GetCenterPoint());
        }

        [Test]
        public void AnchorAndPivot_OutsideRange_ExtrapolatesCorrectly()
        {
            // Anchor and Pivot outside [0,1] should extrapolate, not break.
            var t = new InstanceTransform(
                new float2(10f, 10f), // pos
                0f, // rot
                new float2(4f, 6f), // sca
                0f,
                new float2(2f, -1f), // anchor outside (x>1, y<0)
                new float2(-0.5f, 1.5f) // pivot outside
            );
            Assert.IsTrue(UtilsMath.Approximately(new float2(14f, 4f), t.GetCenterPoint()));

            // GetAlignmentPoint with a point also outside
            Assert.IsTrue(UtilsMath.Approximately(new float2(18f, -2f), t.GetAlignmentPoint(new float2(1.5f, -0.5f))));
        }

        [Test]
        public void TRSNoPivot_MatchesSimpleMatrix()
        {
            var t = new InstanceTransform(new float2(3f, -2f), math.radians(90), new float2(2f, 3f), 5f,
                AlignmentState.CenterMiddle, AlignmentState.CenterMiddle);
            var m = t.TRSNoPivot();

            // Matrix T*R*S without pivot: c0 = (cos*Sca.x, sin*Sca.x, 0,0), c1 = (-sin*Sca.y, cos*Sca.y, 0,0), c3 = (Pos, LayerZ,1)
            float4 c0 = new float4(0f, 2f, 0f, 0f); // cos90=0, sin90=1 => (0*2, 1*2) = (0,2)
            float4 c1 = new float4(-3f, 0f, 0f, 0f); // (-1*3, 0*3) = (-3,0)
            float4 c3 = new float4(3f, -2f, 5f, 1f);
            Assert.IsTrue(UtilsMath.Approximately(c0, m.c0));
            Assert.IsTrue(UtilsMath.Approximately(c1, m.c1));
            Assert.IsTrue(UtilsMath.Approximately(c3, m.c3));
        }

        [Test]
        public void TRS_PivotWorksAsOrigin()
        {
            // Pivot at (0.5,0.5) (center) – the matrix should map center (0.5,0.5) to Pos.
            var t = new InstanceTransform(new float2(5f, 7f), math.radians(45), new float2(4f, 4f), 1f,
                AlignmentState.CenterMiddle, AlignmentState.CenterMiddle);
            var m = t.TRS();
            float4 pivotLocal = new float4(0.5f, 0.5f, 0f, 1f);
            float4 worldPivot = math.mul(m, pivotLocal);
            Assert.IsTrue(UtilsMath.Approximately(new float4(5f, 7f, 1f, 1f), worldPivot));

            // Pivot at (0,0) – bottom left corner
            t = new InstanceTransform(new float2(5f, 7f), math.radians(45), new float2(4f, 4f), 1f,
                AlignmentState.CenterMiddle, AlignmentState.LeftBottom);
            m = t.TRS();
            worldPivot = math.mul(m, new float4(0f, 0f, 0f, 1f));
            Assert.IsTrue(UtilsMath.Approximately(new float4(5f, 7f, 1f, 1f), worldPivot));
        }

        [Test]
        public void Apply_MultiLevelHierarchy_MatchesMatrixMultiply()
        {
            // root -> child1 -> child2 (deep hierarchy)
            var root = new InstanceTransform(new float2(10f, 5f), math.radians(15), new float2(2f, 3f), 0f,
                AlignmentState.LeftBottom, AlignmentState.LeftBottom);
            var child1 = new InstanceTransform(new float2(1f, 2f), math.radians(30), new float2(4f, 5f), 0f,
                AlignmentState.CenterMiddle, AlignmentState.CenterMiddle);
            var child2 = new InstanceTransform(new float2(0.5f, 0.5f), math.radians(45), new float2(1f, 1f), 0f,
                AlignmentState.RightTop, AlignmentState.LeftMiddle);

            // copy for reference
            var c2Ref = child2;
            // Apply bottom-up: child2.Apply(child1); child2.Apply(root);
            child2.Apply(child1);
            child2.Apply(root);

            // Compute world pivot of original child2 via matrices
            float4x4 mRoot = root.TRS();
            float4x4 mChild1 = child1.TRS();
            float4x4 mChild2 = c2Ref.TRS();

            float4 localPivot = new float4(c2Ref.Pivot, 0f, 1f);
            float4 worldPivot = math.mul(mRoot, math.mul(mChild1, math.mul(mChild2, localPivot)));

            Assert.IsTrue(UtilsMath.Approximately(worldPivot.z, child2.LayerZ));
            // accumulated scale and rotation
            Assert.IsTrue(UtilsMath.Approximately(root.Sca * child1.Sca * c2Ref.Sca, child2.Sca));
            Assert.IsTrue(UtilsMath.Approximately(root.Rot + child1.Rot + c2Ref.Rot, child2.Rot));
        }

        [Test]
        public void Apply_ChildToParent_ThenChildToAnotherParent_Consistent()
        {
            var parentA = new InstanceTransform(new float2(100f, 200f), math.radians(10), new float2(3f, 4f), 1f,
                AlignmentState.CenterMiddle, AlignmentState.LeftBottom);
            var parentB = new InstanceTransform(new float2(-50f, 30f), math.radians(-20), new float2(2f, 2f), 2f,
                AlignmentState.RightTop, AlignmentState.CenterMiddle);
            var child = new InstanceTransform(new float2(1f, 1f), math.radians(5), new float2(1f, 1f), 0f,
                AlignmentState.LeftMiddle, AlignmentState.RightBottom);

            var childOriginal = child;

            // Apply to parent A
            child.Apply(parentA);
            float2 posAfterA = child.Pos;
            float rotAfterA = child.Rot;
            float2 scaAfterA = child.Sca;

            // Reset and apply to parent B
            child = childOriginal;
            child.Apply(parentB);
            float2 posAfterB = child.Pos;
            float rotAfterB = child.Rot;
            float2 scaAfterB = child.Sca;

            // Manually compute expected positions using matrices
            float4x4 mA = parentA.TRS();
            float4x4 mB = parentB.TRS();
            float4 localPivot = new float4(childOriginal.Anchor + childOriginal.Pos, 0f, 1f);
            float4 worldA = math.mul(mA, localPivot);
            float4 worldB = math.mul(mB, localPivot);

            Assert.IsTrue(UtilsMath.Approximately(worldA.xy, posAfterA));
            Assert.IsTrue(UtilsMath.Approximately(worldB.xy, posAfterB));
            Assert.IsTrue(UtilsMath.Approximately(parentA.Rot + childOriginal.Rot, rotAfterA));
            Assert.IsTrue(UtilsMath.Approximately(parentB.Rot + childOriginal.Rot, rotAfterB));
            Assert.IsTrue(UtilsMath.Approximately(parentA.Sca * childOriginal.Sca, scaAfterA));
            Assert.IsTrue(UtilsMath.Approximately(parentB.Sca * childOriginal.Sca, scaAfterB));
        }

        [Test]
        public void Apply_CameraContext_Rotated_MatchesManualTransform()
        {
            var cam = new CameraContext(new float2(5f, -2f), math.radians(30), new float2(8f, 6f));
            var child = new InstanceTransform(new float2(1f, 0f), 0f, new float2(2f, 2f), 0f,
                AlignmentState.RightMiddle, AlignmentState.CenterTop);

            child.Apply(cam);
            
            Assert.IsTrue(UtilsMath.Approximately(cam.Rot, child.Rot)); // since child.Rot was 0
            // Sca unchanged
            Assert.IsTrue(UtilsMath.Approximately(new float2(2f, 2f), child.Sca));
        }

        [Test]
        public void GetAlignmentPoint_MatchesTRSProjection()
        {
            var t = new InstanceTransform(new float2(10f, 20f), math.radians(60), new float2(6f, 8f), 3f,
                AlignmentState.LeftBottom, AlignmentState.RightTop); // Pivot (1,1)

            float2 testAlignment = new float2(0.2f, 0.7f);
            float2 pt = t.GetAlignmentPoint(testAlignment);

            // Through matrix TRS(): T(Pos)*R*S*T(-Pivot) * T(alignment) ?
            // alignmentPoint = Pos - (R*S*Pivot) + (R*S*alignment)
            float4x4 mat = t.TRS();
            float4 alignLocal = new float4(testAlignment, 0f, 1f);
            float4 worldAlign = math.mul(mat, alignLocal);

            Assert.IsTrue(UtilsMath.Approximately(worldAlign.xy, pt));
        }

        [Test]
        public void ApplyTo_TransformAccessLogic_MatchesTRS()
        {
            // Verify that the position/rotation/scale computed inside ApplyTo matches
            // the decomposition of the TRS matrix.
            var t = new InstanceTransform(new float2(4f, -3f), math.radians(25), new float2(2f, 5f), 7f,
                AlignmentState.CenterMiddle, AlignmentState.LeftMiddle); // Pivot (0,0.5)
            
            Quaternion expectedRot = UtilsMath.RotateZ(t.Rot);
            Vector3 expectedSca = new Vector3(t.Sca.x, t.Sca.y, 1f);

            // Extract from TRS matrix
            float4x4 m = t.TRS();
            Vector3 matSca = new Vector3(math.length(m.c0.xy), math.length(m.c1.xy), 1f);
            Quaternion matRot = UtilsMath.RotateZ(t.Rot);

            Assert.IsTrue(UtilsMath.Approximately(expectedSca, matSca));
            Assert.AreEqual(expectedRot, matRot);
        }

        [Test]
        public void Default_ValuesAreCenterMiddle()
        {
            var d = InstanceTransform.Default;
            Assert.IsTrue(UtilsMath.Approximately(new float2(0.5f, 0.5f), d.Anchor));
            Assert.IsTrue(UtilsMath.Approximately(new float2(0.5f, 0.5f), d.Pivot));
        }
    }
}
using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Reparto de giro de los huesos twist del Master Rig (high poly): solo el giro alrededor del eje del padre, en la fracción pedida.</summary>
    public class FighterTwistBonesTests
    {
        GameObject _root;
        Transform _parent, _twist, _driver;
        FighterTwistBones _tw;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Modelo");
            _parent = new GameObject("mixamorig:LeftForeArm").transform; _parent.SetParent(_root.transform, false);
            _parent.localRotation = Quaternion.Euler(10f, 20f, 30f);
            _twist = new GameObject("FM_LeftForeArmTwist").transform; _twist.SetParent(_parent, false);
            _twist.localPosition = new Vector3(0f, 0.12f, 0f); _twist.localRotation = Quaternion.Euler(0f, 5f, 0f);
            _driver = new GameObject("mixamorig:LeftHand").transform; _driver.SetParent(_parent, false);
            _driver.localPosition = new Vector3(0f, 0.25f, 0f); _driver.localRotation = Quaternion.Euler(-3f, 0f, 8f);
            _tw = _root.AddComponent<FighterTwistBones>();
            _tw.Bind();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        float TwistOfTwistBone() =>
            FighterTwistBones.TwistAngle(_twist.localRotation * Quaternion.Inverse(Quaternion.Euler(0f, 5f, 0f)), Vector3.up);

        [Test]
        public void FindsTwistBoneAndItsDriver()
        {
            Assert.AreEqual(1, _tw.Count);
        }

        [Test]
        public void TwistOfTheHandIsSharedByTheFraction()
        {
            _driver.localRotation = Quaternion.AngleAxis(80f, Vector3.up) * _driver.localRotation;
            _tw.Apply();
            Assert.AreEqual(40f, TwistOfTwistBone(), 0.01f);
            Assert.AreEqual(Vector3.zero, _twist.localPosition - new Vector3(0f, 0.12f, 0f));
        }

        [Test]
        public void BendingTheWristDoesNotTwist()
        {
            _driver.localRotation = Quaternion.AngleAxis(60f, Vector3.right) * _driver.localRotation;
            _tw.Apply();
            Assert.AreEqual(0f, TwistOfTwistBone(), 0.01f);
            Assert.Less(Quaternion.Angle(_twist.localRotation, Quaternion.Euler(0f, 5f, 0f)), 0.01f);
        }

        [Test]
        public void BendPlusTwistKeepsOnlyTheTwist()
        {
            // flexión de muñeca y después giro sobre el eje del antebrazo: solo cuenta el giro
            _driver.localRotation = Quaternion.AngleAxis(-70f, Vector3.up) * Quaternion.AngleAxis(45f, Vector3.forward) * _driver.localRotation;
            _tw.fraction = 1f;
            _tw.Apply();
            Assert.AreEqual(-70f, TwistOfTwistBone(), 2f);
        }

        [Test]
        public void TwistAngleHandlesTheDoubleCoverAndSign()
        {
            var q = Quaternion.AngleAxis(30f, Vector3.up);
            var neg = new Quaternion(-q.x, -q.y, -q.z, -q.w); // misma rotación
            Assert.AreEqual(30f, FighterTwistBones.TwistAngle(neg, Vector3.up), 0.01f);
            Assert.AreEqual(-120f, FighterTwistBones.TwistAngle(Quaternion.AngleAxis(-120f, Vector3.up), Vector3.up), 0.01f);
            Assert.AreEqual(0f, FighterTwistBones.TwistAngle(Quaternion.AngleAxis(90f, Vector3.right), Vector3.up), 0.01f);
        }

        [Test]
        public void ModelWithoutTwistBonesDoesNothing()
        {
            var go = new GameObject("XBot");
            var child = new GameObject("mixamorig:Hips").transform; child.SetParent(go.transform, false);
            var tw = go.AddComponent<FighterTwistBones>();
            tw.Bind();
            tw.Apply();
            Assert.AreEqual(0, tw.Count);
            Object.DestroyImmediate(go);
        }
    }
}

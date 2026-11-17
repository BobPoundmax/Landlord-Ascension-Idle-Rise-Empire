using System.Collections;
using System.IO;
using Landlord.Bootstrap;
using Landlord.Core.Commands;
using Landlord.Core.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Landlord.PlayMode.Tests
{
    /// <summary>Smoke test of the Bootstrap scene: GameRoot boots, the UI is built and reacts to commands.</summary>
    public class GameScreenPlayTests
    {
        private GameRoot _root;

        [UnitySetUp]
        public IEnumerator LoadBootstrap()
        {
            SceneManager.LoadScene("Bootstrap");
            yield return null;
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root, "GameRoot missing in Bootstrap scene");
        }

        [UnityTest]
        public IEnumerator Screen_IsBuiltWithAllCards()
        {
            yield return null;
            Assert.IsNotNull(_root.View);
            Assert.AreEqual(_root.Balance.PropertyCount, _root.View.Cards.Count);
        }

        [UnityTest]
        public IEnumerator Time_AdvancesStorages()
        {
            var start = _root.State.Run.Clock;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Greater(_root.State.Run.Clock, start);
        }

        [UnityTest]
        public IEnumerator Knock_AndBuy_ThroughSession()
        {
            var r = _root.Knock();
            Assert.AreEqual(KnockPhase.Stash, r.Phase);
            Assert.Greater(_root.State.Run.Cash, 0);

            _root.State.Run.Cash = 1000; // test setup only
            Assert.IsTrue(_root.BuyProperty(1, BuyAmount.One).Success);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(1, _root.State.Run.Properties[1].Count);
        }

        [UnityTest]
        public IEnumerator Screenshot_ForReview()
        {
            // Populate a mid-game look, then render the main camera (Screen Space - Camera canvas) to a PNG.
            var run = _root.State.Run;
            run.Cash = 123456;
            run.Properties[0].Count = 12;
            run.Properties[1].Count = 8;
            run.Properties[2].Count = 3;
            run.Groups[0].AutomationStage = 1; // bouncer in Slums: shows the group strip with the next step
            new Landlord.Core.Simulation(_root.Balance).Advance(_root.State, 400);
            _root.Knock();
            _root.View.Refresh();
            yield return null;

            const int width = 1080, height = 1920;
            var camera = Camera.main;
            var rt = new RenderTexture(width, height, 24);
            camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            camera.targetTexture = null;
            RenderTexture.active = null;

            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "ui_v0.png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}

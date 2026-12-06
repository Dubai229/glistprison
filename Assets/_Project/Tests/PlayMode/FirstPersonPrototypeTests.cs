using System.Collections;
using GlistPrison.Interactions;
using GlistPrison.Networking;
using GlistPrison.Player;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GlistPrison.Tests
{
    public sealed class FirstPersonPrototypeTests
    {
        private Scene prototype;

        [UnityTest]
        public IEnumerator OfflinePlayerCollidesWithDoorThenHostSpawnsOwnedPlayer()
        {
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/PrisonPrototype.unity", LoadSceneMode.Single);
            prototype = SceneManager.GetActiveScene();
            yield return null;
            var offline = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.That(offline, Is.Not.Null);
            Assert.That(offline.HasControl && offline.ViewCamera.enabled, Is.True, "Offline preview must have a camera and controls.");
            offline.SetControl(false);
            offline.transform.SetPositionAndRotation(new Vector3(0, 0.1f, -5), Quaternion.Euler(0, -90, 0));
            offline.SetControl(true);
            Physics.SyncTransforms();

            // Actual CharacterController movement: the closed cell door must block entry.
            for (int i = 0; i < 50; i++)
            {
                offline.Move(Vector2.up, false, false, false, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(offline.transform.position.x, Is.GreaterThan(-2.35f));
            var door = GameObject.Find("Cell 1 Door").GetComponent<PrisonDoor>();
            door.Interact(offline);
            Assert.That(door.IsOpen, Is.True);
            yield return new WaitForSeconds(0.9f);
            for (int i = 0; i < 30; i++)
            {
                offline.Move(Vector2.up, false, false, false, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(offline.transform.position.x, Is.LessThan(-3f), "Opening the door must allow entry into the cell.");

            var session = Object.FindFirstObjectByType<NetworkSession>();
            var manager = session.GetComponent<NetworkManager>();
            Assert.That(session.StartHost(), Is.True);
            float deadline = Time.realtimeSinceStartup + 10;
            while ((manager.LocalClient?.PlayerObject == null || offline.gameObject.activeSelf) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(manager.LocalClient.PlayerObject, Is.Not.Null);
            var owned = manager.LocalClient.PlayerObject.GetComponent<FirstPersonController>();
            Assert.That(owned.HasControl && owned.ViewCamera.enabled, Is.True);
            Assert.That(offline.gameObject.activeSelf, Is.False, "Offline preview must not remain active in a network session.");
            Assert.That(manager.LocalClient.PlayerObject.GetComponent<OwnerNetworkTransform>(), Is.Not.Null);
            manager.Shutdown();
            deadline = Time.realtimeSinceStartup + 10;
            while (manager.ShutdownInProgress && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Assert.That(offline.gameObject.activeSelf && offline.HasControl, Is.True, "Disconnect must restore the offline preview.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var managers = Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            foreach (var manager in managers) manager.Shutdown();
            float deadline = Time.realtimeSinceStartup + 10;
            foreach (var manager in managers)
            {
                while (manager != null && manager.ShutdownInProgress && Time.realtimeSinceStartup < deadline) yield return null;
                if (manager != null) Object.Destroy(manager.gameObject);
            }
            yield return null;
            if (prototype.IsValid() && prototype.isLoaded)
            {
                var empty = SceneManager.CreateScene("After Prototype Test");
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(prototype);
            }
        }
    }
}

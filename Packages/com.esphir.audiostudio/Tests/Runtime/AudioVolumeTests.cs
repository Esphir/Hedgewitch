// Play mode tests for slider to decibel conversion
using NUnit.Framework;
using UnityEngine;

namespace AudioStudio.Tests
{
    public class AudioVolumeTests
    {
        [TestCase(1f, 0f)]
        [TestCase(0.5f, -6.0206f)]
        [TestCase(0.1f, -20f)]
        [TestCase(0f, -80f)]
        [TestCase(2f, 0f)]
        public void LinearConvertsToDecibels(float linear, float decibels)
        {
            Assert.AreEqual(decibels, AudioVolume.LinearToDecibels(linear), 1e-3f);
        }

        [Test]
        public void DecibelsRoundTripToLinear()
        {
            Assert.AreEqual(0.25f, AudioVolume.DecibelsToLinear(AudioVolume.LinearToDecibels(0.25f)), 1e-4f);
            Assert.AreEqual(0f, AudioVolume.DecibelsToLinear(-80f));
        }
    }
}

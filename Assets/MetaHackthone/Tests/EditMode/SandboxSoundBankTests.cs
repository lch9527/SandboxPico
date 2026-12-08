using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PhysicalAssembly.Tests
{
    public sealed class SandboxSoundBankTests
    {
        [Test] public void ShippingBankContainsEveryCueWithValidRoutingAndVariations()
        {
            var bank=Resources.Load<SandboxSoundBank>("SandboxSoundBank");Assert.IsNotNull(bank);
            Assert.AreEqual(Enum.GetValues(typeof(SandboxSoundCue)).Length,bank.Sounds.Length);
            foreach(var sound in bank.Sounds) {
                Assert.IsNotNull(bank.Group(sound.Bus),sound.Cue.ToString());
                Assert.IsTrue(sound.Clips.Length>0 && sound.Clips.All(c=>c),sound.Cue.ToString());
                Assert.That(sound.Volume,Is.InRange(0,1));Assert.Greater(sound.MaxDistance,sound.MinDistance);
                if(sound.Cue<=SandboxSoundCue.WheelTick || sound.Cue>=SandboxSoundCue.WoodImpact && sound.Cue<=SandboxSoundCue.MetalImpact
                    || sound.Cue==SandboxSoundCue.GrabWheel || sound.Cue==SandboxSoundCue.GrabDrill)
                    Assert.GreaterOrEqual(sound.Clips.Distinct().Count(),4,sound.Cue.ToString());
            }
        }
        // The background music repeats forever: its last frame must flow into its first with no gap, dip or click.
        // Checked on the WAV Unity encodes (a compressed clip's samples can't be read in the editor).
        [Test] public void MusicLoopsSeamlessly()
        {
            var clip=Resources.Load<SandboxSoundBank>("SandboxSoundBank").Music;
            Assert.IsNotNull(clip,"sandbox music");
            Assert.AreNotEqual(AudioClipLoadType.Streaming,clip.loadType,"streamed clips can glitch at the loop point on Android");
            var bytes=System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(clip));
            int ch=BitConverter.ToInt16(bytes,22),rate=BitConverter.ToInt32(bytes,24),at=12,size=0;
            Assert.AreEqual(16,BitConverter.ToInt16(bytes,34),"16-bit PCM");
            while(at+8<=bytes.Length){size=BitConverter.ToInt32(bytes,at+4);if(System.Text.Encoding.ASCII.GetString(bytes,at,4)=="data"){at+=8;break;}at+=8+size+(size&1);}
            int frames=size/(2*ch);
            float Left(int frame)=>BitConverter.ToInt16(bytes,at+frame*2*ch)/32768f;
            var steps=Enumerable.Range(0,frames-1).Select(i=>Mathf.Abs(Left(i+1)-Left(i))).OrderBy(x=>x).ToArray();
            float wrap=Mathf.Abs(Left(0)-Left(frames-1)),typical=steps[(int)(steps.Length*.99f)];
            Assert.LessOrEqual(wrap,typical,"no click where the loop wraps");
            int window=rate/20;
            float Rms(int from)=>Mathf.Sqrt(Enumerable.Range(from,window).Average(i=>Left(i)*Left(i)));
            float head=Rms(0),tail=Rms(frames-window);
            Assert.Greater(head,.005f,"no silent gap at the start");
            Assert.That(head/tail,Is.InRange(.5f,2f),"no level dip across the loop point");
        }
        [Test] public void ShippingClipsHaveHeadroomAndContinuousLoopSeams()
        {
            var bank=Resources.Load<SandboxSoundBank>("SandboxSoundBank");
            foreach(var sound in bank.Sounds) foreach(var clip in sound.Clips) {
                Assert.AreEqual(1,clip.channels,clip.name);Assert.AreEqual(48000,clip.frequency,clip.name);
                Assert.IsTrue(clip.LoadAudioData());var data=new float[clip.samples];Assert.IsTrue(clip.GetData(data,0));
                Assert.Less(data.Max(x=>Mathf.Abs(x)),.7f,clip.name);Assert.Greater(data.Max(x=>Mathf.Abs(x)),.05f,clip.name);
                if(sound.Cue>=SandboxSoundCue.Rolling && sound.Cue<=SandboxSoundCue.Water) Assert.Less(Mathf.Abs(data[0]-data[data.Length-1]),.04f,clip.name);
                else {Assert.Less(Mathf.Abs(data[0]),.001f,clip.name);Assert.Less(Mathf.Abs(data[data.Length-1]),.001f,clip.name);}
                var importer=(AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad,importer.defaultSampleSettings.loadType);
                Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData,clip.name);
            }
        }
    }
}

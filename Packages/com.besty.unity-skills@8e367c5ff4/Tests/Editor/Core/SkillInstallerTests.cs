using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace UnitySkills.Tests.Core
{
    [TestFixture]
    public class SkillInstallerTests
    {
        [Test]
        public void KimiPaths_UseKimiCodeSkillDirectories()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            Assert.That(Path.GetFullPath(SkillInstaller.KimiProjectPath), Is.EqualTo(
                Path.Combine(projectRoot, ".kimi-code", "skills", "unity-skills")));
            Assert.That(Path.GetFullPath(SkillInstaller.KimiGlobalPath), Is.EqualTo(
                Path.Combine(userProfile, ".kimi-code", "skills", "unity-skills")));
        }

        [Test]
        public void InstallCustom_KimiCode_WritesSkillAndAgentConfiguration()
        {
            var targetPath = Path.Combine(
                Path.GetTempPath(), "UnitySkillsTests", Guid.NewGuid().ToString("N"));

            try
            {
                var result = SkillInstaller.InstallCustom(targetPath, "KimiCode");

                Assert.That(result.success, Is.True, result.message);
                var skillPath = Path.Combine(targetPath, "SKILL.md");
                Assert.That(File.Exists(skillPath), Is.True);
                Assert.That(File.ReadAllText(skillPath), Does.StartWith("---\nname: unity-skills\n"));

                var configPath = Path.Combine(targetPath, "scripts", "agent_config.json");
                Assert.That(File.Exists(configPath), Is.True);
                Assert.That(File.ReadAllText(configPath), Does.Contain("\"agentId\": \"KimiCode\""));
            }
            finally
            {
                if (Directory.Exists(targetPath))
                    Directory.Delete(targetPath, true);
            }
        }
    }
}

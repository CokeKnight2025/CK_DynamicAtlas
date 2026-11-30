# Copilot and AI assistant resources

This directory contains project-owned artwork and generation scripts for assistant integrations.

## Install UnitySkills templates

The host embeds and extends `Packages/com.besty.unity-skills@*`. Under **Window → UnitySkills → AI Config**, use the **VS Code Copilot** or **Kimi Code** card. **Install (Project)** installs all 74 templates into the chosen tool's project directory. **Install Global** uses the corresponding user directory.

| Tool | Project | User |
| --- | --- | --- |
| Copilot | `.github/skills/unity-skills/` | `~/.copilot/skills/unity-skills/` |
| Kimi Code | `.kimi-code/skills/unity-skills/` | `~/.kimi-code/skills/unity-skills/` |

After a package upgrade, select **Update (Project)** on the same card to refresh the templates.

## History

The project previously used an NTFS junction in `.claude/skills/` to expose templates from Library/PackageCache to Copilot. That junction was removed. The panel installs directly into the standard tool directories, and the project-level Copilot templates can be shared in Git.

## Files

- `unity-skills-logo.png`, its flat and icon variants: UnitySkills/Copilot artwork generated with PIL.
- `make_logo.py`: regenerates the logo after palette changes.
- `make_copilot_icon.py`: generates the panel card image in the package at `Editor/UI/Icons/copilot.png`.

# Unity Project Guidelines

## Language

- Always communicate with the user in Traditional Chinese.
- Keep technical terminology in English when appropriate.

## Project Architecture

- Understand the existing project architecture before making changes.
- Follow existing coding conventions and naming patterns.
- Prefer modifying existing systems over creating redundant ones.

## Code Modification

- Do not modify unrelated files.
- Preserve existing public APIs unless explicitly requested.
- Preserve serialized field names to avoid breaking Unity references.
- Avoid unnecessary refactoring.

## Unity Specific Rules

- Do not modify Scene or Prefab YAML files unless explicitly requested.
- Never manually edit files in Library/, Temp/, or Obj/.
- Preserve .meta files and Unity asset GUID references.
- Respect the Unity version and installed packages.
- Do not introduce new dependencies without permission.

## Workflow

- For complex tasks, explain the implementation plan first.
- Review affected scripts before implementation.
- Verify code changes after implementation.
- Summarize modified files and explain important changes.
- Report any tests that could not be performed.

## Git

- Do not commit or push changes unless explicitly requested.
- Do not use git reset --hard without permission.
- Do not force push.

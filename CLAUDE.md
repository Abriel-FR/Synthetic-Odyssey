# Synthetic Odyssey

Idle desktop pet for Windows. Jérémie, the owner of the project, writes in French.

## Languages

Jérémie's rule: the repository is preferably in English.

- **On GitHub:** everything is written in English. This covers documentation, `ROADMAP.md`, release notes, pull request titles and descriptions, comments, commit messages and code.
- **In the game:** all content is in English.
- **With Jérémie:** always answer in French.

## Delegation rule

Goal: save tokens on the most expensive model. The Chef is the main session, on Opus.

| Work | Who |
| --- | --- |
| Collect: search, list, extract | `commis` (Haiku) |
| Understand code or a long document, compare sources | `sous-chef` (Sonnet) |
| Think, design, decide, write the code, run commands, check | Chef (Opus) |

This rule is Jérémie's standing request to use these two subagents, without asking again.

- **Delegate when there is far more to read than the answer needs.** A subagent starts without context and has a fixed cost: for a short file already located or an obvious search, the Chef does it.
- **Give a complete assignment**: the precise question, where to look, the answer format wanted. The subagent does not see the conversation.
- **Group** related questions in a single assignment, and send only one agent at a time on a question.
- **Do not redo their work.** The Chef only opens the cited passages that a decision depends on.
- If the Commis is not enough, move up to the Sous-chef; if the Sous-chef is not enough, the Chef takes the question back.

## Roadmap

`ROADMAP.md` holds the sprints and the backlog. Read it before starting work on the game, and update it in the same pull request as that work.

## Obsidian notes

Jérémie's rule: the Obsidian notes are the second brain of the project. Documentation is built from them, and they stay up to date.

- **Where:** on Jérémie's PC, in the vault `J:\Obsidian Vault\Claude`. Start from the note "Synthetic Odyssey", in `Projets`, linked from `INDEX`.
- **On that PC:** read this note before working, then the linked notes that concern the task.
- **In the cloud:** the vault is not reachable. Rely on the project memory and `ROADMAP.md`.
- **Updates:** the thread "Ranger le projet dans Obsidian" is the only one that edits the notes, following Obsidian good practices. Have every decision, approval or finished step passed on to it.

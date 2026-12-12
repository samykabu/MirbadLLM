# Phase 2 package "chat": the Playground

Branch `redesign/c-phase2-chat`, worktree `work/c-p2-chat`, preview port 8093.

## 1. State

In work. Written so far: `Pages/Chat.razor` and `.css` rebuilt as option C's screen `chat`, the scoped service
`ChatSession` (`src/MirbadLLM.Web/ChatSession.cs`, registered in `Program.cs` next to `Toasts`). Left: tests, the
browser checks, the screenshots, sections 2 to 5 of this file.

A session that continues: read `Chat.razor` (the comment at its top), `ChatSession.cs`, then run
`dotnet test tests/MirbadLLM.UnitTests --filter "FullyQualifiedName~ChatTests"`.

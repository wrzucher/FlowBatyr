# FlowBatyr

1. Read [main-vision.md](main-vision.md) before any work. It is the owner's vision and the reason behind this library.
2. Never edit, format, translate, move or delete `main-vision.md`, even when asked to. Only the product owner changes it, by hand. If something in it looks outdated, say so in your reply.

This repository is public. Commits, tests, examples and documents must not contain work data, people's names, email addresses, tokens, or names, texts and code from private repositories. Examples use a fictional car dealership.

- Everything except `main-vision.md` is in English: code, comments, tests, documents. A Russian plan file is allowed as test data for the Russian words of the format.
- .NET 10, `Nullable` enabled, warnings as errors. Delivery requires passing `dotnet build` and `dotnet test`.
- The top of a class reads as a story, with the details in named functions below. Use named types instead of tuples, and `Func` only where the caller supplies one. Style rules live in `.editorconfig` and fail the build. Do not suppress them.
- `FlowBatyr` depends on FocusBatyr only. `FlowBatyr.Ai` adds `Microsoft.Extensions.AI.Abstractions`. `FlowBatyr.Files` adds YamlDotNet. A model provider appears only in samples.
- Flow keeps no memory of its own. What is decided, by whom, and on what basis is read from Focus.
- A plan has order, rows, conditions and a limit of returns. No loops, no formulas, no arrows back: a step runs again because its inputs changed.
- Choose the simplest option. No guards, caches or locks "just in case"; add them when a requirement needs them.
- The public API is listed in [docs/requirements.md](docs/requirements.md). A new or changed public type or member is shown to the owner first.
- Comments say what the code does not. Do not restate the code in words.

## Tests are requirements

[docs/requirements.md](docs/requirements.md) is the contract. Each test covers one requirement. A requirement can have several tests, one for each scenario. A new requirement goes to that file first and is approved by the owner.

- The test's `<summary>` is the requirement's ID and text, word for word. The method name says the requirement in words.
- `[Requirement<T>(nameof(T.Member))]` from `ControlBatyr.Requirements` links the test to the public member it is about.
- The body has `// Arrange`, `// Act` and `// Assert`. It stays short, and each assertion checks one named value.
- Tests use the real Focus store, floors and dependency injection. Fakes stand only for the outside world: a model, a warehouse.

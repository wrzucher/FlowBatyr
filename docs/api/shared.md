# Shared models

[Library API](index.md)

## Models

<a id="type-flowbatyr-callstate"></a>

### CallState

The outcome of a single specialist invocation.

| Value | Description |
| --- | --- |
| Completed = 0 | The specialist returned normally. |
| Failed = 1 | Resolution or execution failed. |
| Canceled = 2 | The desk, its scope or the caller canceled this invocation. |

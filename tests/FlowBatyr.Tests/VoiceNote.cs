using FlowBatyr.Ai;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Tests;

internal sealed record VoiceNote(string Caption, DataContent Audio) : IAiContentSource
{
    public IReadOnlyList<AIContent> ToAiContent() => [new TextContent(Caption), Audio];
}

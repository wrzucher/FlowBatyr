using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

/// <summary>A projected value that supplies its own content for a model request.</summary>
public interface IAiContentSource
{
    /// <summary>Returns the visible parts of this card in presentation order.</summary>
    IReadOnlyList<AIContent> ToAiContent();
}

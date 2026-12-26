using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed class AiSpecialist(
    AiRunner runner,
    Presentation presentation,
    string? instruction,
    string? profile,
    ChatOptions? options,
    Func<IReadOnlyList<Fact>, IAnswer> createAnswer,
    FactKey<string>? instructionSource,
    string? expectedSource,
    int maxAttempts = 2) : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        AiRunner.ValidateAttempts(maxAttempts);
        if (instructionSource is not null && (await desk.GetAsync(instructionSource))?.Value != expectedSource)
        {
            throw new FocusException("The instruction source does not match the prepared file.");
        }

        var prompt = await presentation.OpenAsync(desk, instruction);
        var answer = createAnswer(prompt.Cards.SelectMany(card => card.Sources).ToArray());
        await runner.SendAsync(desk, prompt, answer, profile, options, maxAttempts);
    }
}

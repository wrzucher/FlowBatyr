using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Ai;

internal sealed class AiSpecialist(
    AiRunner runner,
    Presentation presentation,
    string? instruction,
    string? profile,
    ChatOptions? options,
    IAnswerSource output,
    FactKey<string>? instructionSource = null,
    string? expectedSource = null,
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
        var answer = output.Prepare(prompt.Cards.SelectMany(card => card.Sources).ToArray());
        await runner.SendAsync(desk, prompt, answer, profile, options, maxAttempts);
    }
}

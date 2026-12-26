using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

namespace FlowBatyr.Ai;

internal sealed class ModelFactory : IModelFactory
{
    public ISpecialist Create(
        IServiceProvider services,
        Role role,
        Definition[] outputs,
        IReadOnlyList<FactKey<string>> cards,
        bool reviewer,
        string source) =>
        new AiSpecialist(
            services.GetRequiredService<AiRunner>(),
            new Presentation(cards),
            DefinitionAnswer.Instruction(role.How!, outputs),
            role.Profile,
            null,
            reviewer ? new StructuredOutput<Review>(PreparedFlow.ReviewKey) : new DefinitionAnswer(outputs),
            PreparedFlow.TextFact,
            source);
}

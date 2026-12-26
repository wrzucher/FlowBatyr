using FocusBatyr;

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
        AiServices.Create(
            services,
            cards,
            DefinitionAnswer.Instruction(role.How!, outputs),
            role.Profile,
            null,
            inputs => reviewer
                ? new StructuredAnswer<Review>(inputs, PreparedFlow.ReviewKey)
                : new DefinitionAnswer(outputs),
            PreparedFlow.TextFact,
            source);
}

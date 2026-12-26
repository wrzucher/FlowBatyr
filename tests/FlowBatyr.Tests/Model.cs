using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using FlowBatyr.Ai;
using FocusBatyr;
using Microsoft.Extensions.AI;

namespace FlowBatyr.Tests;

internal sealed class Model(params string[] answers) : IChatClient
{
    internal sealed record RequestLog(ChatMessage[] Messages, ChatOptions? Options);

    internal List<RequestLog> Calls { get; } = [];

    internal Func<CancellationToken, Task<ChatResponse>>? Respond
    {
        get; init;
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(new RequestLog(messages.ToArray(), options));
        return Respond?.Invoke(cancellationToken) ?? Task.FromResult(new ChatResponse(
            new ChatMessage(ChatRole.Assistant, answers[Calls.Count - 1]))
        {
            Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 4 }
        });
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

internal sealed class Journal : List<AiCall>, IAiJournal
{
    internal Func<AiCall, Task>? BeforeRecord
    {
        get; set;
    }

    internal List<AiCall> Requests { get; } = [];

    public Task StartedAsync(AiCall call)
    {
        Requests.Add(call);
        return Task.CompletedTask;
    }

    public async Task RecordAsync(AiCall call)
    {
        if (BeforeRecord is not null)
        {
            await BeforeRecord(call);
        }

        Add(call);
    }
}

internal static class Sales
{
    internal static readonly FactKey<string> Reply = new();
    internal static readonly FactKey<string> Note = new();
}

[SeenBy(Dealership.Writer)]
internal sealed record Catalog(Car[] Cars, string[] Colors);

internal sealed record Car([property: Key] string Code);

internal sealed record Choice([property: OneOf<Catalog>(nameof(Catalog.Cars))] string Code);

internal sealed record Shortlist(Choice[] Cars);

[Description("Choose a car for this buyer.")]
internal sealed record Offer([Description("Model on offer")] string Model, int Price);

internal sealed record Check(
    [property: Put] Verdict Verdict,
    [property: Put(typeof(Sales), nameof(Sales.Note))] string? Note,
    [property: Put] Choice Choice,
    [property: Put] Remark? Remark,
    string Explanation);

internal sealed record Quote(int Price, int Discount) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Discount > Price)
        {
            yield return new ValidationResult("Discount exceeds the price.");
        }
    }
}

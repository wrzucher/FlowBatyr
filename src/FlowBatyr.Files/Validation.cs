using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader
{
    private readonly HashSet<string> planned = [];
    private readonly HashSet<string> conditions = [];

    private void ReadRow(YamlNode node)
    {
        var step = Block(node, "Plan", "Decide", "When", "Returns");
        var returns = 0;
        if (step.TryGetValue("Returns", out var count) &&
            (!int.TryParse(Scalar(count), out returns) || returns < 0))
            Error(Line(count), "Returns must be a whole number of zero or more.");

        var row = new Row([], [], returns);
        if (!step.TryGetValue("Decide", out var decide) || decide is YamlSequenceNode { Children.Count: 0 })
            Error(Line(node), "Name at least one fact in Decide.");
        else
        {
            foreach (var entry in Names(decide))
            {
                if (!facts.TryGetValue(entry.Name, out var fact))
                    Unknown(entry.Line, "fact", entry.Name, facts.Keys);
                else if (fact.By is null)
                    Error(entry.Line, $"'{entry.Name}' needs a specialist in By before it can be decided.");
                else if (!planned.Add(fact.Name))
                    Error(entry.Line, $"'{fact.Name}' is already in the plan.");
                else
                    row.Decisions.Add(fact);
            }
        }

        foreach (var test in Pairs(step.GetValueOrDefault("When"), "When"))
        {
            if (!facts.TryGetValue(test.Name, out var fact))
            {
                Unknown(test.Line, "fact", test.Name, facts.Keys);
                continue;
            }
            conditions.Add(test.Name);
            var code = Scalar(test.Value);
            if (!fact.Options.ContainsKey(code)) Unknown(Line(test.Value), $"option of '{test.Name}'", code, fact.Options.Keys);
            row.Conditions.Add((fact, code));
        }

        foreach (var left in row.Decisions)
        {
            foreach (var right in row.Decisions.Where(other => other != left))
            {
                if (left.By == right.By)
                    Error(Line(node), $"List one decision for '{left.By}' in this row.");
                else
                {
                    IEnumerable<Definition> outputs = roles.GetValueOrDefault(left.By!)?.How is null
                        ? [left] : facts.Values.Where(f => f.By == left.By);
                    foreach (var output in outputs.Where(f => f.Visible(right.By!)))
                        Error(Line(node), $"'{right.By}' sees '{output.Name}'. Put these decisions in separate rows.");
                }
            }
        }
        rows.Add(row);
    }

    private void Validate()
    {
        var authors = rows.SelectMany(row => row.Decisions).Select(f => f.By).ToHashSet();
        foreach (var fact in facts.Values)
        {
            if (fact.By is not null && roles.ContainsKey(fact.By) && !authors.Contains(fact.By))
                Error(fact.Line, $"Nobody decides '{fact.Name}'. Add a step for '{fact.By}'.");
            if (!planned.Contains(fact.Name) && !conditions.Contains(fact.Name) && !roles.Keys.Any(fact.Visible))
                Error(fact.Line, $"Nobody sees '{fact.Name}'. Use it in the plan or add Seen.");
            CheckReferences(fact, null);
            foreach (var code in fact.Options.Keys) CheckReferences(fact, code);
        }
    }

    private void CheckReferences(Definition fact, string? option)
    {
        var done = new HashSet<string>();
        var path = new List<string>();
        foreach (var who in roles.Keys) Visit(who);

        void Visit(string who)
        {
            if (done.Contains(who) || fact.Template(who, option) is not { } words) return;
            path.Add(who);
            foreach (System.Text.RegularExpressions.Match match in Words.Slot.Matches(words.Text))
            {
                var other = match.Groups[1].Value;
                if (other == "value" || fact.Fields.Contains(other) || !roles.ContainsKey(other)) continue;
                if (path.Contains(other))
                    Error(words.Line, $"Circular card reference in '{fact.Name}': {string.Join(" -> ", path.Append(other))}.");
                else Visit(other);
            }
            path.RemoveAt(path.Count - 1);
            done.Add(who);
        }
    }
}

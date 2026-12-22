using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader
{
    private readonly HashSet<string> planned = [];
    private readonly HashSet<string> conditions = [];
    private readonly HashSet<string> invalidFacts = [];

    private void ReadRow(YamlNode node)
    {
        var map = Block(node, "Plan", "Decide", "When", "Returns", "Require", "At once");
        var row = new List<FileStep>();
        if (map.TryGetValue("At once", out var group))
        {
            if (map.Count != 1) Error(Line(node), "Put Decide, When, Returns and Require inside At once.");
            if (group is not YamlSequenceNode { Children.Count: > 0 } items)
                Error(Line(group), "At once needs a list of steps.");
            else
                foreach (var item in items)
                    AddSteps(row, item, Block(item, "At once", "Decide", "When", "Returns", "Require"));
        }
        else AddSteps(row, node, map);

        CheckPeers(row, Line(node));
        rows.Add(row);
    }

    private void AddSteps(List<FileStep> row, YamlNode node, Dictionary<string, YamlNode> step)
    {
        var returns = 0;
        if (step.TryGetValue("Returns", out var count) &&
            (!int.TryParse(Scalar(count), out returns) || returns < 0))
            Error(Line(count), "Returns must be a whole number of zero or more.");

        var tests = new List<(Definition, string)>();
        foreach (var test in Pairs(step.GetValueOrDefault("When"), "When"))
        {
            if (!facts.TryGetValue(test.Name, out var input))
            {
                Unknown(test.Line, "fact", test.Name, facts.Keys);
                continue;
            }
            conditions.Add(test.Name);
            tests.Add((input, OptionCode(input, test.Value)));
        }

        if (!step.TryGetValue("Decide", out var decide) || decide is YamlSequenceNode { Children.Count: 0 })
        {
            Error(Line(node), "Name at least one fact in Decide.");
            return;
        }

        foreach (var entry in Names(decide))
        {
            if (!facts.TryGetValue(entry.Name, out var fact))
                Unknown(entry.Line, "fact", entry.Name, facts.Keys);
            else if (fact.By is null)
            {
                if (invalidFacts.Add(fact.Name))
                    Error(entry.Line, $"'{entry.Name}' needs a specialist in By before it can be decided.");
            }
            else if (!planned.Add(fact.Name))
                Error(entry.Line, $"'{fact.Name}' is already in the plan.");
            else
            {
                var required = step.TryGetValue("Require", out var option) ? OptionCode(fact, option) : null;
                row.Add(new FileStep(fact, tests, returns, required));
            }
        }
    }

    private string OptionCode(Definition fact, YamlNode node)
    {
        var code = Scalar(node);
        if (!fact.Options.ContainsKey(code))
            Unknown(Line(node), $"option of '{fact.Name}'", code, fact.Options.Keys);
        return code;
    }

    private void CheckPeers(List<FileStep> row, int line)
    {
        if (row.Count < 2) return;
        foreach (var step in row)
        {
            var left = step.Fact;
            if (invalidFacts.Contains(left.Name)) continue;
            IEnumerable<Definition> outputs = roles[left.By!].How is null
                ? [left] : facts.Values.Where(f => f.By == left.By);
            foreach (var other in row.Where(peer => peer != step && !invalidFacts.Contains(peer.Fact.Name)))
            {
                var who = other.Fact.By!;
                if (left.By == who) Error(line, $"List one decision for '{who}' in this row.");
                else
                    foreach (var output in outputs.Where(f => f.Visible(who) || other.Conditions.Any(c => c.Fact == f)))
                        Error(line, $"'{who}' sees '{output.Name}'. Put these decisions in separate rows.");
            }
        }
    }

    private void Validate()
    {
        var authors = rows.SelectMany(row => row).Select(step => step.Fact.By).ToHashSet();
        foreach (var fact in facts.Values)
        {
            var before = errors.Count;
            CheckReferences(fact, null);
            foreach (var code in fact.Options.Keys) CheckReferences(fact, code);
            if (invalidFacts.Contains(fact.Name) || errors.Count > before) continue;

            if (fact.By is not null && !authors.Contains(fact.By))
                Error(fact.Line, $"Nobody decides '{fact.Name}'. Add a step for '{fact.By}'.");
            else if (!planned.Contains(fact.Name) && !conditions.Contains(fact.Name) && !roles.Keys.Any(fact.Visible))
                Error(fact.Line, $"Nobody sees '{fact.Name}'. Use it in the plan or add Seen.");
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

using YamlDotNet.RepresentationModel;

namespace FlowBatyr.Files;

internal sealed partial class Reader
{
    private readonly HashSet<string> invalidFacts = [];
    private readonly HashSet<string> planned = [];
    private Command? lead;

    private void ReadCommand(YamlNode node)
    {
        var map = Block(node, "Plan", "Call", "Together", "Lead", "Answer", "Reviewer", "Attempts");
        var line = Line(node);
        if (lead is not null)
        {
            Error(line, "Lead must be the last command.");
        }

        if (map.ContainsKey("Lead") && !map.ContainsKey("Together") && !map.ContainsKey("Call"))
        {
            ReadLead(map, line);
        }
        else if (map.Keys.Count() == 1 && map.TryGetValue("Call", out var call))
        {
            commands.Add(new Command([ReadRole(call)], line));
        }
        else if (map.Keys.Count() == 1 && map.GetValueOrDefault("Together") is YamlSequenceNode { Children.Count: > 0 } group)
        {
            var members = group.Children.Select(ReadRole).ToArray();
            if (members.Distinct().Count() != members.Length)
            {
                Error(line, "Together requires different specialists.");
            }

            commands.Add(new Command(members, line));
        }
        else
        {
            Error(line, "Use one Call, a non-empty Together list or a Lead with Answer.");
        }
    }

    private string ReadRole(YamlNode node)
    {
        var name = Scalar(node);
        if (!roles.ContainsKey(name))
        {
            Unknown(Line(node), "specialist", name, roles.Keys);
        }

        planned.Add(name);
        return name;
    }

    private void ReadLead(BlockMap map, int line)
    {
        var who = ReadRole(map["Lead"]);
        var reviewer = map.TryGetValue("Reviewer", out var check) ? ReadRole(check) : null;
        var attempts = ReadAttempts(map, reviewer, line);
        if (!map.TryGetValue("Answer", out var answer))
        {
            Error(line, "Lead requires Answer.");
            return;
        }

        var name = Scalar(answer);
        if (!facts.TryGetValue(name, out var fact))
        {
            Unknown(Line(answer), "fact", name, facts.Keys);
            return;
        }

        if (fact.By != who || fact.Optional || fact.Accumulates)
        {
            Error(Line(answer), $"'{name}' must be a required single answer by '{who}'.");
        }

        if (reviewer is not null && (reviewer == who || !fact.Visible(reviewer)))
        {
            Error(line, $"A different reviewer must see '{name}' through Seen.");
        }

        lead = new Command([who], line, fact, reviewer, attempts);
        commands.Add(lead);
    }

    private int ReadAttempts(BlockMap map, string? reviewer, int line)
    {
        if (!map.TryGetValue("Attempts", out var value))
        {
            if (reviewer is not null)
            {
                Error(line, "Reviewer requires Attempts.");
            }

            return 1;
        }

        if (reviewer is null || !int.TryParse(Scalar(value), out var count) || count < 1)
        {
            Error(Line(value), "Attempts requires Reviewer and a positive whole number.");
            return 1;
        }

        return count;
    }

    private void Validate()
    {
        foreach (var binding in bindings.Where(key => !facts.ContainsKey(key.Name)))
        {
            Unknown(1, "fact binding", binding.Name, facts.Keys);
        }

        foreach (var command in commands.Where(c => c.Roles.Length > 1))
        {
            CheckPeers(command);
        }

        foreach (var role in roles.Values.Where(r => r.How is not null && planned.Contains(r.Name)))
        {
            var hasOutput = facts.Values.Any(f => f.By == role.Name);
            if (hasOutput == (lead?.Reviewer == role.Name))
            {
                var command = commands.FirstOrDefault(c => c.Roles.Contains(role.Name) || c.Reviewer == role.Name);
                if (command is null)
                {
                    continue;
                }

                Error(command.Line, hasOutput
                    ? $"Reviewer '{role.Name}' writes Review automatically. Remove its By outputs."
                    : $"Model '{role.Name}' needs an output with By.");
            }
        }

        foreach (var fact in facts.Values)
        {
            ValidateFact(fact);
        }
    }

    private void CheckPeers(Command command)
    {
        foreach (var output in facts.Values.Where(f => f.By is not null && command.Roles.Contains(f.By)))
        {
            foreach (var who in command.Roles.Where(w => w != output.By && output.Visible(w)))
            {
                Error(command.Line, $"'{who}' sees '{output.Name}'. Put these calls in separate groups.");
            }
        }
    }

    private void ValidateFact(Definition fact)
    {
        var before = errors.Count;
        CheckReferences(fact, null);
        foreach (var option in fact.Options)
        {
            CheckReferences(fact, option.Code);
        }

        if (invalidFacts.Contains(fact.Name) || errors.Count > before)
        {
            return;
        }

        if (fact.By is not null && !planned.Contains(fact.By))
        {
            Error(fact.Line, $"Nobody decides '{fact.Name}'. Add a call for '{fact.By}'.");
        }
        else if (fact.By is null && !roles.Keys.Any(fact.Visible))
        {
            Error(fact.Line, $"Nobody sees '{fact.Name}'. Add Seen.");
        }
    }

    private void CheckReferences(Definition fact, string? option)
    {
        var done = new HashSet<string>();
        var path = new List<string>();
        foreach (var who in roles.Keys)
        {
            Visit(who);
        }

        void Visit(string who)
        {
            if (done.Contains(who) || fact.Template(who, option) is not { } words)
            {
                return;
            }

            path.Add(who);
            foreach (System.Text.RegularExpressions.Match match in Words.Slot.Matches(words.Text))
            {
                var other = match.Groups[1].Value;
                if (other == "value" || fact.Fields.Contains(other) || !roles.ContainsKey(other))
                {
                    continue;
                }

                if (path.Contains(other))
                {
                    Error(words.Line, $"Circular card reference in '{fact.Name}': {string.Join(" -> ", path.Append(other))}.");
                }
                else
                {
                    Visit(other);
                }
            }

            path.RemoveAt(path.Count - 1);
            done.Add(who);
        }
    }
}

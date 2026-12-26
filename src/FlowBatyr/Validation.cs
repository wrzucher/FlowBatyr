using System.Text.RegularExpressions;

namespace FlowBatyr;

internal sealed partial class Compiler
{
    private readonly HashSet<string> invalidFacts = [];
    private readonly HashSet<string> planned = [];
    private Command? lead;

    private void ReadPlan(IReadOnlyList<PlanCommand> plan)
    {
        if (plan.Count == 0)
        {
            Error(0, "Plan needs at least one step.");
        }

        var final = false;
        foreach (var step in plan)
        {
            if (final)
            {
                Error(step.Line, "Lead must be the last command.");
            }

            if (step.Lead is not null && step.Call is null && step.Together is null)
            {
                ReadLead(step, step.Lead);
                final = true;
            }
            else if (step.Lead is null && step.Answer is null && step.Reviewer is null && step.Attempts is null)
            {
                ReadGroup(step);
            }
            else
            {
                InvalidCommand(step.Line);
            }
        }
    }

    private void InvalidCommand(int line) =>
        Error(line, "Use one Call, a non-empty Together list or a Lead with Answer.");

    private void ReadGroup(PlanCommand step)
    {
        if (step.Call is not null && step.Together is null)
        {
            commands.Add(new Command([ReadRole(step.Call, step.Line)], step.Line));
        }
        else if (step.Call is null && step.Together is { Count: > 0 } group)
        {
            var members = group.Select(name => ReadRole(name, step.Line)).ToArray();
            if (members.Distinct().Count() != members.Length)
            {
                Error(step.Line, "Together requires different specialists.");
            }

            commands.Add(new Command(members, step.Line));
        }
        else
        {
            InvalidCommand(step.Line);
        }
    }

    private string ReadRole(string name, int line)
    {
        if (!Required(line, "specialist name", name))
        {
            return "";
        }

        if (!roles.ContainsKey(name))
        {
            Unknown(line, "specialist", name, roles.Keys);
        }

        planned.Add(name);
        return name;
    }

    private void ReadLead(PlanCommand step, string name)
    {
        var who = ReadRole(name, step.Line);
        var reviewer = step.Reviewer is { } check ? ReadRole(check, step.Line) : null;
        if (reviewer is not null && step.Attempts is null)
        {
            Error(step.Line, "Reviewer requires Attempts.");
        }
        else if (step.Attempts is not null && (reviewer is null || step.Attempts < 1))
        {
            Error(step.Line, "Attempts requires Reviewer and a positive whole number.");
        }

        if (string.IsNullOrWhiteSpace(step.Answer))
        {
            Error(step.Line, "Lead requires Answer.");
            return;
        }

        if (!facts.TryGetValue(step.Answer, out var fact))
        {
            Unknown(step.Line, "fact", step.Answer, facts.Keys);
            return;
        }

        if (fact.By != who || fact.Optional || fact.Accumulates)
        {
            Error(step.Line, $"'{fact.Name}' must be a required single answer by '{who}'.");
        }

        if (reviewer is not null && (reviewer == who || !fact.Visible(reviewer)))
        {
            Error(step.Line, $"A different reviewer must see '{fact.Name}' through Seen.");
        }

        lead = new Command([who], step.Line, fact, reviewer, step.Attempts ?? 1);
        commands.Add(lead);
    }

    private void Validate()
    {
        foreach (var binding in bindings.Where(key => !facts.ContainsKey(key.Name)))
        {
            Unknown(0, "fact binding", binding.Name, facts.Keys);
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
            foreach (Match match in Words.Slot.Matches(words.Text))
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

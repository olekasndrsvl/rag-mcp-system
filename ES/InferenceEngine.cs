namespace Lab5;

public class InferenceEngine(KnowledgeBase knowledgeBase)
{
    private readonly Dictionary<string, List<Rule>> rulesByConclusion = knowledgeBase.Rules
        .GroupBy(rule => rule.Conclusion.Id, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(
            group => group.Key,
            group => group.ToList(),
            StringComparer.OrdinalIgnoreCase);

    public InferenceResult Forward(IEnumerable<KnownFact> input)
    {
        return ApplyRules(input, knowledgeBase.Rules);
    }

    public InferenceResult Backward(string goal, IEnumerable<KnownFact> input)
    {
        if (!knowledgeBase.Facts.TryGetValue(goal, out var target))
            throw new ArgumentException($"Неизвестная цель '{goal}'.");

        var knownFacts = input.ToDictionary(fact => fact.Id, StringComparer.OrdinalIgnoreCase);

        var searchProofs = new Dictionary<string, Proof>(StringComparer.OrdinalIgnoreCase); // найденные док-ва
        var activeGoals = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // для защиты от зацикливаний
        var cycleNotes = new HashSet<string>(); // пометки о циклических ветках
        var stack = new Stack<GoalFrame>(); 

        PushGoal(target);

        while (stack.Count > 0)
        {
            var frame = stack.Peek();

            if (knownFacts.TryGetValue(frame.Goal.Id, out var knownFact))
            {
                searchProofs[frame.Goal.Id] = new Proof(knownFact, 0, null, [], true);
                CompleteGoal(success: true);
                continue;
            }

            if (frame.ChildFailed)
            {
                // Одна из посылок текущего правила не доказана.
                // Отбрасываем только это правило и пробуем дальше
                frame.ChildFailed = false;
                frame.RuleIndex++;
                frame.PremiseIndex = 0;
                continue;
            }

            if (frame.RuleIndex >= frame.CandidateRules.Count)
            {
                CompleteGoal(success: false);
                continue;
            }

            var rule = frame.CandidateRules[frame.RuleIndex];

            if (frame.PremiseIndex >= rule.Premises.Count)
            {
                // Все доказаны.
                var depth = rule.Premises.Max(fact => searchProofs[fact.Id].Depth) + 1;
                
                searchProofs[frame.Goal.Id] = new Proof(frame.Goal, depth, rule, rule.Premises);
                CompleteGoal(success: true);
                continue;
            }

            var premise = rule.Premises[frame.PremiseIndex];

            if (searchProofs.ContainsKey(premise.Id))
            {
                frame.PremiseIndex++;
                continue;
            }

            if (activeGoals.Contains(premise.Id))
            {
                // эта ветвь циклическая.
                cycleNotes.Add($"Ветвь {frame.Goal.Id} → {premise.Id} образует цикл и пропущена.");
                frame.RuleIndex++;
                frame.PremiseIndex = 0;
                continue;
            }

            PushGoal(premise);
        }

        if (!searchProofs.ContainsKey(target.Id))
        {
            return new InferenceResult
            {
                Proofs = new Dictionary<string, Proof>(StringComparer.OrdinalIgnoreCase),
                Trace = [],
                CycleNotes = cycleNotes.ToList(),
                Success = false
            };
        }

        var plan = BuildPlan(target.Id, searchProofs);
        return ApplyRules(plan.Axioms, plan.Rules, target, cycleNotes.ToList());

        void PushGoal(Fact fact)
        {
            var candidates = rulesByConclusion.TryGetValue(fact.Id, out var rules) ? rules : [];

            stack.Push(new GoalFrame(fact, candidates));
            activeGoals.Add(fact.Id);
        }

        void CompleteGoal(bool success)
        {
            var completed = stack.Pop();
            activeGoals.Remove(completed.Goal.Id);

            if (!success && stack.Count > 0)
                stack.Peek().ChildFailed = true;
        }
    }

    private static InferenceResult ApplyRules(IEnumerable<KnownFact> input,
        List<Rule> rules, 
        Fact? target = null,
        List<string>? cycleNotes = null)
    {
        var proofs = Seed(input);
        var trace = new List<Proof>();
        var changed = true;

        while (changed && (target is null || !proofs.ContainsKey(target.Id)))
        {
            changed = false;

            foreach (var rule in rules)
            {
                if (proofs.ContainsKey(rule.Conclusion.Id))
                    continue;

                if (!rule.Premises.All(fact => proofs.ContainsKey(fact.Id)))
                    continue;

                var depth = rule.Premises.Max(fact => proofs[fact.Id].Depth) + 1;
                var proof = new Proof(rule.Conclusion, depth, rule, rule.Premises);

                proofs[rule.Conclusion.Id] = proof;
                trace.Add(proof);
                changed = true;

                if (target is not null && rule.Conclusion.Id.Equals(
                        target.Id,
                        StringComparison.OrdinalIgnoreCase))
                    break;
            }
        }

        return new InferenceResult
        {
            Proofs = proofs,
            Trace = trace,
            CycleNotes = cycleNotes ?? [],
            Success = target is null || proofs.ContainsKey(target.Id)
        };
    }

    private static ProofPlan BuildPlan(string goal, Dictionary<string, Proof> searchProofs)
    {
        var axioms = new List<KnownFact>(); // очищенный список аксиом(без лишних)
        
        var axiomIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // множество уже добавленных в план аксиом
        
        var rules = new List<Rule>(); // правила в порядке применения
        
        var emittedFacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase); //  факты, чьи правила уже добавлены в итоговый план
        
        var stack = new Stack<(string FactId, bool Expanded)>();

        stack.Push((goal, false));

        while (stack.Count > 0)
        {
            var (factId, expanded) = stack.Pop();
            if (!searchProofs.TryGetValue(factId, out var proof))
                throw new InvalidOperationException($"Для факта '{factId}' отсутствует найденное доказательство.");

            if (proof.IsInitial)
            {
                if (axiomIds.Add(proof.Fact.Id))
                    axioms.Add(proof.Fact as KnownFact ?? new KnownFact(proof.Fact));
                continue;
            }

            if (proof.Rule is null || emittedFacts.Contains(factId))
                continue;

            if (expanded)
            {
                emittedFacts.Add(factId);
                rules.Add(proof.Rule);
                continue;
            }

            stack.Push((factId, true));
            for (var i = proof.Premises.Count - 1; i >= 0; i--)
                stack.Push((proof.Premises[i].Id, false));
        }

        return new ProofPlan(axioms, rules);
    }

    /// <summary>
    /// Заполнить массив начальными "доказательствами"
    /// </summary>
    /// <param name="input">Набор известных фактов(аксиом)</param> 
    /// <returns></returns>
    private static Dictionary<string, Proof> Seed(IEnumerable<KnownFact> input)
    {
        var result = new Dictionary<string, Proof>(StringComparer.OrdinalIgnoreCase);

        foreach (var fact in input)
            if (!result.ContainsKey(fact.Id))
                result[fact.Id] = new Proof(fact, 0, null, [], true);

        return result;
    }

}

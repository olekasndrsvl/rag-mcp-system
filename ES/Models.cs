namespace Lab5;

public record Fact(
    string Id, // id факта
    string Description, // описание факта
    double? Confidence = null); // пока только хранится

public record Rule(
    string Id, // id правила
    List<Fact> Premises, // факты-условия вывода
    Fact Conclusion, // результат вывода по правилу
    string Description, // описание правила
    double Confidence); // коэффициент уверенности

// Известный факт — это обычный факт, включённый в начальное множество.
public record KnownFact(
    string Id,
    string Description,
    double? Confidence = null) : Fact(Id, Description, Confidence)
{
    public KnownFact(Fact fact)
        : this(fact.Id, fact.Description, fact.Confidence)
    {
    }
}

public record Proof(
    Fact Fact, // доказанный факт
    int Depth, // глубина вывода(для дебагинга)
    Rule? Rule, // правило по которому вывели
    List<Fact> Premises, // какие факты нужны были для доказательства
    bool IsInitial = false); // является аксиомой

public sealed class GoalFrame(Fact goal, List<Rule> candidateRules)
{
    public Fact Goal { get; } = goal;
    public List<Rule> CandidateRules { get; } = candidateRules;
    public int RuleIndex { get; set; }
    public int PremiseIndex { get; set; }
    public bool ChildFailed { get; set; }
}

public sealed record ProofPlan(List<KnownFact> Axioms, List<Rule> Rules);

public class KnowledgeBase
{
    public Dictionary<string, Fact> Facts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<Rule> Rules { get; set; } = []; 
}

public class InferenceResult
{
    public Dictionary<string, Proof> Proofs { get; set; } = new(StringComparer.OrdinalIgnoreCase); // доказанные утверждения

    public List<Proof> Trace { get; set; } = []; // Путь доказательства
    public List<string> CycleNotes { get; set; } = []; // пометки о циклах(для бонуски)
    public bool Success { get; set; } // Успех!?
}

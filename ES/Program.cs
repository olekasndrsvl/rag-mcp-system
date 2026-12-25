using Lab5;

var app = WebApplication.CreateBuilder(args).Build();
var kb = KnowledgeBaseLoader.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
var engine = new InferenceEngine(kb);

app.MapGet("/facts", () => kb.Facts.Values.Select(f => new { f.Id, f.Description }));
app.MapPost("/forward", (ForwardRequest request) => Infer(request.Facts, null));
app.MapPost("/backward", (BackwardRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Goal) || !kb.Facts.ContainsKey(request.Goal))
        return Results.BadRequest(new { error = "Неизвестная или отсутствующая цель.", request.Goal });

    return Infer(request.Facts, kb.Facts[request.Goal].Id);
});

app.Run();

IResult Infer(string[]? facts, string? goal)
{
    if (facts is null)
        return Results.BadRequest(new { error = "Укажите массив facts." });

    var input = new List<KnownFact>();
    foreach (var id in facts.Distinct(StringComparer.OrdinalIgnoreCase))
    {
        if (string.IsNullOrWhiteSpace(id) || !kb.Facts.TryGetValue(id, out var fact))
            return Results.BadRequest(new { error = "Неизвестный факт.", id });

        input.Add(new KnownFact(fact));
    }

    var result = goal is null ? engine.Forward(input) : engine.Backward(goal, input);
    return Results.Ok(new
    {
        goal,
        result.Success,
        facts = result.Proofs.Keys,
        trace = result.Trace.Select(p => new
        {
            rule = p.Rule!.Id,
            premises = p.Premises.Select(f => f.Id),
            conclusion = p.Fact.Id,
            explanation = p.Rule.Description,
            p.Depth
        }),
        result.CycleNotes
    });
}

record ForwardRequest(string[]? Facts);
record BackwardRequest(string[]? Facts, string? Goal);

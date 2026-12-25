using System.Globalization;

namespace Lab5;

public static class KnowledgeBaseLoader
{
    public static KnowledgeBase Load(string dataDirectory)
    {
        var factsPath = Path.Combine(dataDirectory, "facts.txt");
        var rulesPath = Path.Combine(dataDirectory, "rules.txt");
        RequireFile(factsPath);
        RequireFile(rulesPath);

        var facts = new Dictionary<string, Fact>(StringComparer.OrdinalIgnoreCase);
        foreach (var (line, number) in DataLines(factsPath))
        {
            var parts = line.Split(';').Select(x => x.Trim()).ToArray();
            
            if (parts.Length is not (2 or 3))
                throw Error(factsPath, number, "Ожидается: id;описание;необязательный CF.");
            
            var confidence = parts.Length == 3 && parts[2].Length > 0 ? ParseConfidence(parts[2], factsPath, number) : (double?)null;
            
            if (!facts.TryAdd(parts[0], new Fact(parts[0], parts[1], confidence)))
                throw Error(factsPath, number, $"Факт '{parts[0]}' объявлен повторно.");
        }

        var rules = new List<Rule>();
        foreach (var (line, number) in DataLines(rulesPath))
        {
            var parts = line.Split(';').Select(x => x.Trim()).ToArray();
            
            if (parts.Length is not (4 or 5))
                throw Error(rulesPath, number, "Ожидается: id;посылки;заключение;объяснение;необязательный CF.");
            
            var premiseIds = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            
            if (premiseIds.Length == 0)
                throw Error(rulesPath, number, "У правила нет посылок.");

            var premises = new List<Fact>();
            foreach (var premiseId in premiseIds)
            {
                if (!facts.TryGetValue(premiseId, out var premise))
                    throw Error(rulesPath, number, $"Неизвестный факт-посылка '{premiseId}'.");
                premises.Add(premise);
            }

            if (!facts.TryGetValue(parts[2], out var conclusion))
                throw Error(rulesPath, number, $"Неизвестный факт-заключение '{parts[2]}'.");

            var confidence = parts.Length == 5 && parts[4].Length > 0 ? ParseConfidence(parts[4], rulesPath, number) : 1.0;
            rules.Add(new Rule(parts[0], premises, conclusion, parts[3], confidence));
        }

        Validate(facts, rules);
        return new KnowledgeBase { Facts = facts, Rules = rules };
    }

    public static List<KnownFact> LoadAxioms(string dataDirectory, KnowledgeBase knowledgeBase)
    {
        var path = Path.Combine(dataDirectory, "axioms.txt");
        RequireFile(path);
        var result = new List<KnownFact>();
        foreach (var (line, number) in DataLines(path))
        {
            var parts = line.Split(';').Select(x => x.Trim()).ToArray();
            
            if (parts.Length is not (1 or 2)) 
                throw Error(path, number, "Ожидается: id;необязательный CF.");
            
            if (!knowledgeBase.Facts.TryGetValue(parts[0], out var definition))
                throw Error(path, number, $"Неизвестный факт '{parts[0]}'.");
            
            if (parts.Length == 2 && parts[1].Length > 0)
                ParseConfidence(parts[1], path, number); // Пока только проверяем формат CF.

            result.Add(new KnownFact(definition));
        }
        return result;
    }

    public static string LoadTarget(string dataDirectory, KnowledgeBase knowledgeBase)
    {
        var path = Path.Combine(dataDirectory, "target.txt");
        RequireFile(path);
        
        var targets = DataLines(path).ToList();
        
        if (targets.Count != 1)
            throw new FormatException($"{Path.GetFileName(path)} должен содержать ровно одну цель.");
        
        var target = targets[0].Line.Trim();
        
        if (!knowledgeBase.Facts.ContainsKey(target))
            throw Error(path, targets[0].Number, $"Неизвестный целевой факт '{target}'.");
        
        return target;
    }

    private static IEnumerable<(string Line, int Number)> DataLines(string path)
    {
        var number = 0;
        foreach (var raw in File.ReadLines(path))
        {
            number++;
            var line = raw.Trim();
            if (line.Length > 0 && !line.StartsWith('#')) 
                yield return (line, number);
        }
    }

    private static double ParseConfidence(string value, string path, int number)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || result is < 0 or > 1)
            throw Error(path, number, $"Коэффициент '{value}' должен быть числом от 0 до 1 (через точку).");
        return result;
    }

    private static void Validate(Dictionary<string, Fact> facts, List<Rule> rules)
    {
        var duplicate = rules.GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        
        if (duplicate is not null)
            throw new FormatException($"Правило '{duplicate.Key}' объявлено повторно.");
        
    }

    private static void RequireFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Не найден файл базы знаний.", path);
    }

    private static FormatException Error(string path, int number, string message) =>
        new($"{Path.GetFileName(path)}, строка {number}: {message}");
}

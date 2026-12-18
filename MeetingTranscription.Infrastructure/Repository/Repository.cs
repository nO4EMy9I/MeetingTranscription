using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using MeetingTranscription.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>Обобщённая реализация репозитория на EF Core.</summary>
public class Repository<T> : IRepository<T> where T : class
{
    // Коллекционные навигации T (Recordings, Words, …) — нужны для слияния
    // дочерних коллекций в UpdateAsync; вычисляются один раз на тип
    private static readonly PropertyInfo[] CollectionNavigations =
        typeof(T).GetProperties()
            .Where(p => p.PropertyType.IsGenericType &&
                        p.PropertyType.GetGenericTypeDefinition() == typeof(ICollection<>))
            .ToArray();

    protected readonly MeetingTranscriptionContext Context;
    protected readonly DbSet<T> Set;

    public Repository(MeetingTranscriptionContext context)
    {
        Context = context;
        Set = Context.Set<T>();
    }

    public async Task<IReadOnlyList<T>> GetAllAsync() =>
        await Set.AsNoTracking().ToListAsync();

    public async Task<IReadOnlyList<T>> GetWhereAsync(Expression<Func<T, bool>> predicate) =>
        await Set.AsNoTracking().Where(predicate).ToListAsync();

    public async Task<T?> GetByIdAsync(Guid id) =>
        await Set.FindAsync(id);

    public async Task AddAsync(T entity)
    {
        await Set.AddAsync(entity);
        await Context.SaveChangesAsync();
    }

    public async Task AddRangeAsync(IEnumerable<T> entities)
    {
        await Set.AddRangeAsync(entities);
        await Context.SaveChangesAsync();
    }

    /// <summary>
    /// Обновление через change tracker (по образцу из задания, Repozitorii.pdf):
    /// существующая сущность грузится вместе с дочерними коллекциями, скалярные
    /// свойства копируются через CurrentValues.SetValues, затем коллекции
    /// сливаются по первичным ключам. Если входящая коллекция пуста или null —
    /// дочерние элементы не трогаются (их удаление выполняется отдельными
    /// DELETE-операциями, а не полной заменой графа).
    /// </summary>
    public async Task UpdateAsync(T entity)
    {
        var entityType = Context.Model.FindEntityType(typeof(T))!;
        var keyNames = entityType.FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray();
        var keyValues = keyNames
            .Select(name => entityType.FindProperty(name)!.PropertyInfo!.GetValue(entity))
            .ToArray();

        // Грузим существующую сущность со всеми дочерними коллекциями.
        // AsSplitQuery обязателен: без него EF Core собирает все Include одним
        // SQL-запросом с LEFT JOIN — декартово произведение коллекций
        // (961 слово × 189 интервал × спикеры ≈ миллионы строк и ~7 секунд).
        // Split-query выполняет отдельный запрос на каждую коллекцию.
        IQueryable<T> query = Set.AsSplitQuery();
        foreach (var navigation in CollectionNavigations)
            query = query.Include(navigation.Name);
        var existing = await query.FirstOrDefaultAsync(KeyPredicate(keyNames, keyValues));
        if (existing is null) return; // существование проверяется контроллером заранее

        // 1. Скалярные свойства сущности
        Context.Entry(existing).CurrentValues.SetValues(entity);

        // 2. Слияние дочерних коллекций по первичным ключам
        foreach (var navigation in CollectionNavigations)
        {
            if (navigation.GetValue(entity) is not IList incoming || incoming.Count == 0)
                continue; // пустая коллекция — дочерние элементы не меняем
            if (navigation.GetValue(existing) is not IList current)
                continue;

            var childKeyNames = Context.Model
                .FindEntityType(navigation.PropertyType.GetGenericArguments()[0])!
                .FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray();

            // Слияние по словарю ключей: O(n) вместо квадратичного скана
            // (на записях с ~1000 слов скан с рефлексией давал ~7 секунд)
            var currentByKey = new Dictionary<string, object>();
            foreach (var currentChild in current.Cast<object>())
                currentByKey[KeyOf(currentChild, childKeyNames)] = currentChild;

            foreach (var incomingChild in incoming)
            {
                var key = KeyOf(incomingChild, childKeyNames);
                if (currentByKey.TryGetValue(key, out var match))
                    Context.Entry(match).CurrentValues.SetValues(incomingChild); // правка существующего
                else
                    current.Add(incomingChild);                                  // новый дочерний элемент
            }

            foreach (var existingChild in current.Cast<object>().ToList())
                if (!currentByKey.ContainsKey(KeyOf(existingChild, childKeyNames)))
                    current.Remove(existingChild);                               // отсутствующие — удалить
        }

        await Context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await Set.FindAsync(id);
        if (entity is null) return;
        Set.Remove(entity);
        await Context.SaveChangesAsync();
    }

    public async Task DeleteWhereAsync(Expression<Func<T, bool>> predicate) =>
        await Set.Where(predicate).ExecuteDeleteAsync();

    /// <summary>Предикат «сущность по значению первичного ключа».</summary>
    private static Expression<Func<T, bool>> KeyPredicate(string[] keyNames, object?[] keyValues)
    {
        var parameter = Expression.Parameter(typeof(T), "e");
        Expression? body = null;
        for (var i = 0; i < keyNames.Length; i++)
        {
            var equal = Expression.Equal(
                Expression.Property(parameter, keyNames[i]),
                Expression.Constant(keyValues[i], keyValues[i]!.GetType()));
            body = body is null ? equal : Expression.AndAlso(body, equal);
        }
        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    /// <summary>Сопоставимый ключ дочернего элемента по свойствам его первичного ключа.</summary>
    private static string KeyOf(object entity, string[] keyNames) =>
        string.Join('|', keyNames.Select(k =>
            KeyProperty(entity.GetType(), k).GetValue(entity)?.ToString() ?? string.Empty));

    // Кэш PropertyInfo: рефлексивный GetProperty на каждый элемент вызывал
    // секунды троттлинга на больших дочерних коллекциях
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Type, string), PropertyInfo> KeyPropertyCache = new();

    private static PropertyInfo KeyProperty(Type type, string name) =>
        KeyPropertyCache.GetOrAdd((type, name), static k => k.Item1.GetProperty(k.Item2)!);
}
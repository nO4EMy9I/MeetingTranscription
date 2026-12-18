using System.Linq.Expressions;

namespace MeetingTranscription.Infrastructure.Repository;

/// <summary>
/// Паттерн «Репозиторий»: стабильный API CRUD-методов для работы с сущностями,
/// не зависящий от того, как данные хранятся (EF Core, файл, другая БД).
/// </summary>
public interface IRepository<T> where T : class
{
    Task<IReadOnlyList<T>> GetAllAsync();
    /// <summary>Выборка по предикату (одним запросом).</summary>
    Task<IReadOnlyList<T>> GetWhereAsync(Expression<Func<T, bool>> predicate);
    Task<T?> GetByIdAsync(Guid id);
    Task AddAsync(T entity);
    Task AddRangeAsync(IEnumerable<T> entities);
    /// <summary>
    /// Обновление через change tracker: существующая сущность грузится из БД,
    /// скалярные свойства копируются, дочерние коллекции сливаются
    /// (новые — добавляются, существующие — обновляются, отсутствующие — удаляются).
    /// </summary>
    Task UpdateAsync(T entity);
    Task DeleteAsync(Guid id);
    /// <summary>Удалить сущности по предикату (одним запросом).</summary>
    Task DeleteWhereAsync(Expression<Func<T, bool>> predicate);
}
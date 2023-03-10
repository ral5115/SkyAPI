//using Microsoft.EntityFrameworkCore;
//using SkyApi.Data;
//using SkyApi.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace SkyApi.Repository
{
    public class EntityFrameworkCoreRepository
    {
        
    }
    //Pending to do
    //public class EntityFrameworkCoreRepository<TEntity> : IEntityFrameworkCoreRepository<TEntity> where TEntity : class
    //{
    //    private SKYApiContext _context;
    //    private DbSet<TEntity> _dbSet;
    //    public EntityFrameworkCoreRepository(/*GTIntegrationEvolutionContext context*/)
    //    {
    //        //_context = context;
    //        //_dbSet = context.Set<TEntity>();
    //    }

    //    public IEnumerable<TEntity> Get() => _dbSet.ToList();

    //    public TEntity Get(int id) => _dbSet.Find(id);
    //    public void Delete(int id)
    //    {
    //        var dataToDelete = _dbSet.Find(id);
    //        _dbSet.Remove(dataToDelete);
    //    }

    //    public void Add(TEntity data) => _dbSet.Add(data);

    //    public void Save() => _context.SaveChanges();

    //    public void Update(TEntity data)
    //    {
    //        _dbSet.Attach(data);
    //        //_context.Entry(data).State = EntityState.Modified;
    //    }
    //}
}

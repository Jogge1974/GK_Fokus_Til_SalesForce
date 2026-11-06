using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MigrateFokusToSF
{
    interface IUnit4Service
    {
        Task<List<Warehouse.StockLevel>> GetStockLevelsAsync(string warehouseId, CancellationToken cancellationToken = default);
    }
}

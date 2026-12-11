using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Model;
using Vectarr.Palooza.DataAccess.IInfrastructure;

namespace Vectarr.Palooza.DataAccess.IRepositories
{
    public interface IJobRepository : IEntityRepository<Job, JobModel>
    {
        List<JobModel> GetWorkshopAvailableJobs();

        /// <summary>
        /// Copies the checkout ship-to onto the linked job. Does not change prices or payment fields.
        /// </summary>
        void ApplyCheckoutShipTo(int jobId, string? city, string? state, string? postalCode, string? country);
    }
}

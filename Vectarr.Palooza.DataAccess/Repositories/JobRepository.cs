using System.Linq.Expressions;
using LinqKit;
using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Model;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.DataAccess.IInfrastructure;
using Vectarr.Palooza.DataAccess.Infrastructure;
using Vectarr.Palooza.DataAccess.IRepositories;
using Vectarr.Palooza.Classes.Privacy;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.DataAccess.Repositories
{
    public class JobRepository : BaseRepository<Job, JobModel>, IJobRepository, IApplicationRepository<Job>
    {
        private readonly IUnitOfWork _unitOfWork;
        public JobRepository(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public Expression<Func<Job, bool>> ApplicationPredicate(int applicationId)
        {
            return entity => entity.Creator.UserAccount.Application.Id == applicationId;
        }

        public override Expression<Func<Job, JobModel>> GetEntityToModelExpression()
        {
            var imageExpression = _unitOfWork.Repositories.ImageRepository.GetEntityToModelExpression().Expand();
            var bidExpression = _unitOfWork.Repositories.BidRepository.GetEntityToModelExpression().Expand();
            var creatorExpression = _unitOfWork.Repositories.CreatorRepository.GetEntityToModelExpression().Expand();
            var qualityCheckExpression = _unitOfWork.Repositories.JobQualityCheckRequestRepository.GetEntityToModelExpression().Expand();
            return entity => new JobModel()
            {
                Id = entity.Id,
                ManufacturingType = entity.ManufacturingType,
                SourceFinish = entity.SourceFinish,
                Tolerance = entity.Tolerance,
                DateCreated = entity.CreatedDate,
                CostVsSpeed = entity.CostVsSpeed,
                Material = entity.Material,
                AdditionalNotes = entity.AdditionalNotes,
                Quantity = entity.Quantity,
                PublishDate = entity.PublishDate,
                ManualPricing = entity.ManualPricing,
                InitialPrice = entity.InitialPrice,
                Status = entity.Status,
                Bids = entity.Bids.AsQueryable().Where(s => !s.IsRemoved && !s.IsHidden).Select(bidExpression).ToList(),
                Files = entity.Files.AsQueryable().Where(s => !s.IsRemoved && !s.IsHidden).Select(imageExpression).ToList(),
                QualityChecks = entity.QualityChecks.AsQueryable().Where(s => !s.IsRemoved && !s.IsHidden).Select(qualityCheckExpression).ToList(),
                Creator = creatorExpression.Invoke(entity.Creator),
                Title = entity.Title,
                Description = entity.Description,
                WorkOrderId = entity.WorkOrder != null ? entity.WorkOrder.Id : null,
                AwardedWorkshopId = entity.WorkOrder != null ? (int?)entity.WorkOrder.WorkshopId : null,
                ShipToCity = entity.ShipToCity,
                ShipToState = entity.ShipToState,
                ShipToPostalCode = entity.ShipToPostalCode,
                ShipToCountry = entity.ShipToCountry,
                BidDeadlineUtc = entity.BidDeadlineUtc,
                RequireQcConfirmation = entity.RequireQcConfirmation,
                QCPercentage = entity.QCPrecentage,
                AutoAcceptQcReport = entity.AutoAcceptQcReport
            };
        }

        public override IQueryable<Job> GetIncludes(IQueryable<Job> query)
        {
            return query.Include(s => s.Files).Include(s => s.QualityChecks);
        }

        protected override Job ModelToEntityInternal(JobModel model, Job entity)
        {
            entity.Tolerance = model.Tolerance;
            entity.ManufacturingType = model.ManufacturingType;
            entity.SourceFinish = model.SourceFinish;
            entity.AdditionalNotes = model.AdditionalNotes;
            entity.CostVsSpeed = model.CostVsSpeed;
            entity.Title = model.Title;
            entity.Description = model.Description;
            entity.PublishDate = model.PublishDate;
            entity.Material = model.Material;
            entity.Quantity = model.Quantity;
            entity.ManualPricing = model.ManualPricing;
            entity.InitialPrice = model.InitialPrice;
            entity.Status = model.Status;
            entity.AutoAcceptQcReport = model.AutoAcceptQcReport;

            entity.RequireQcConfirmation = model.RequireQcConfirmation;
            entity.QCPrecentage = model.QCPercentage;
            entity.ShipToCity = Clean(model.ShipToCity);
            entity.ShipToState = Clean(model.ShipToState);
            entity.ShipToPostalCode = Clean(model.ShipToPostalCode);
            entity.ShipToCountry = Clean(model.ShipToCountry);
            entity.BidDeadlineUtc = model.BidDeadlineUtc;

            if (model.Id == 0)
            {
                entity.CreatorId = _unitOfWork.Creator.Id;
                if (string.IsNullOrWhiteSpace(entity.ShipToCity)
                    && string.IsNullOrWhiteSpace(entity.ShipToState)
                    && string.IsNullOrWhiteSpace(entity.ShipToPostalCode)
                    && string.IsNullOrWhiteSpace(entity.ShipToCountry)
                    && _unitOfWork.Creator?.Address != null)
                {
                    var address = _unitOfWork.Creator.Address;
                    entity.ShipToCity = address.City;
                    entity.ShipToState = address.State;
                    entity.ShipToPostalCode = address.PostalCode;
                    entity.ShipToCountry = string.IsNullOrWhiteSpace(address.CountryCode) ? null : address.CountryCode;
                }
            }

            var existingImages = entity.Files ?? new List<Image>();
            var updatedImages = new List<Image>();
            if (model.Files != null)
            {
                foreach (var image in model.Files.ToList())
                {
                    var existingImage = existingImages.FirstOrDefault(x => x.Id == image.Id) ?? _unitOfWork.Repositories.ImageRepository.GetEntityById(image.Id);
                    existingImage.JobId = entity.Id;
                    updatedImages.Add(existingImage);
                }
            }
            entity.Files = _unitOfWork.Repositories.ImageRepository.ReplaceCollection(existingImages, updatedImages);

            var existingJobQualityChecks = entity.QualityChecks ?? new List<JobQualityCheckRequest>();
            var updatedJobQualityChecks = new List<JobQualityCheckRequest>();
            if (model.QualityChecks != null)
            {
                foreach (var qualityCheck in model.QualityChecks.ToList())
                {
                    var existingQualityCheck = existingJobQualityChecks.FirstOrDefault(x => x.Id == qualityCheck.Id) ?? new JobQualityCheckRequest();
                    existingQualityCheck = _unitOfWork.Repositories.JobQualityCheckRequestRepository.ModelToEntity(qualityCheck, existingQualityCheck);
                    updatedJobQualityChecks.Add(existingQualityCheck);
                }
            }
            entity.QualityChecks = _unitOfWork.Repositories.JobQualityCheckRequestRepository.ReplaceCollection(existingJobQualityChecks, updatedJobQualityChecks);


            return entity;
        }

        private static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        protected override void RegisterDependencies()
        {
            RegisterDependentProperty(x => x.Bids, UnitOfWork.Repositories.BidRepository);
        }

        public void ApplyCheckoutShipTo(int jobId, string? city, string? state, string? postalCode, string? country)
        {
            if (string.IsNullOrWhiteSpace(city) && string.IsNullOrWhiteSpace(state)
                && string.IsNullOrWhiteSpace(postalCode) && string.IsNullOrWhiteSpace(country))
            {
                return;
            }

            var job = GetEntityById(jobId, skipApplicationCheck: true);
            if (job == null)
            {
                return;
            }

            job.ShipToCity = Clean(city);
            job.ShipToState = Clean(state);
            job.ShipToPostalCode = Clean(postalCode);
            job.ShipToCountry = Clean(country);
            Update(job);
        }

        public List<JobModel> GetWorkshopAvailableJobs()
        {
            var workshop = _unitOfWork.Workshop;

            var capabilityValues = workshop.WorkshopCapabilities?
                .Select(s => s.Capability)
                .ToList();

            // Keep this aligned with WorkshopOpenJobRules. A pending bid does not hide the job.
            // Awarded work stays off the list. A bid deadline in the past stays off the list.
            var jobs = GetEntitiesQueryable(skipApplicationCheck: true)
                .Where(w => w.Status == JobStatusEnum.Published
                && !w.IsRemoved && !w.ManualPricing
                && w.WinningBidId == null
                && !w.Bids.Any(b => !b.IsRemoved && b.Status == BidStatusEnum.Accepted)
                && (w.BidDeadlineUtc == null || w.BidDeadlineUtc > DateTime.UtcNow)
                && capabilityValues != null
                && capabilityValues.Contains(w.ManufacturingType)).OrderByDescending(w => w.CreatedDate)
                .Select(GetEntityToModelExpression())
                .ToList();

            foreach (var job in jobs)
            {
                ApplyMarketplacePrivacy(job);
            }

            return jobs;
        }

        protected override void ApplyMarketplacePrivacy(JobModel model)
        {
            MarketplacePrivacy.Apply(model, MarketplaceViewerContext.Current(UnitOfWork));
        }

    }
}

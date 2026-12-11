using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.DataAccess;
using Vectarr.Palooza.Exceptions;

namespace Vectarr.Palooza.ApiBusiness.Services.WorkOrderServices
{
    public class ChatMessageServices : BaseManager<ChatMessageModel>
    {
        private readonly IUnitOfWork _unitOfWork;

        public ChatMessageServices(IUnitOfWork unitOfWork) : base(unitOfWork, unitOfWork.Repositories.ChatMessageRepository)
        {
            _unitOfWork = unitOfWork;
        }

        public override ChatMessageModel Save(ChatMessageModel item, bool doValidation = false, bool saveInternal = false)
        {
            if (_unitOfWork.WriteBlockCode() == OffPlatformContactPolicy.BannedCode)
            {
                throw new ErrorValidationException(OffPlatformContactPolicy.BannedCode);
            }

            var original = item.Message;
            var matches = OffPlatformContactDetector.Scan(original);
            if (matches.Count > 0)
            {
                item.HeldForReview = true;
                item.ReviewStatus = OffPlatformContactPolicy.UnderReview;
            }

            var saved = base.Save(item, doValidation, saveInternal);
            if (matches.Count > 0)
            {
                _unitOfWork.HoldChatMessage(saved.Id, original ?? "");
                saved.Message = original;
                saved.HeldForReview = true;
                saved.ReviewStatus = OffPlatformContactPolicy.UnderReview;
            }

            return saved;
        }
    }
}

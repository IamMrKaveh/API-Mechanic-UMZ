using Application.Common.Events;
using Application.Media.Contracts;
using Application.Notification.Contracts;
using Application.Media.Features.Shared;
using Application.ProductQnA.Contracts;
using Application.ProductQnA.EventHandlers;
using Application.ProductQnA.Features.Commands.AnswerQuestion;
using Application.ProductQnA.Features.Commands.AttachMediaToReview;
using Application.ProductQnA.Features.Commands.ModerateQuestion;
using Application.ProductQnA.Features.Commands.SubmitProductQuestion;
using Application.ProductQnA.Features.Commands.UploadReviewMedia;
using Application.ProductQnA.Features.Queries.ListProductQuestions;
using Application.ProductQnA.Features.Shared;
using Domain.Media.Aggregates;
using Domain.Media.Enums;
using Domain.Media.Interfaces;
using Domain.Media.ValueObjects;
using Domain.Notification.ValueObjects;
using Domain.Product.Interfaces;
using Domain.Product.ValueObjects;
using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.Enums;
using Domain.ProductQnA.Events;
using Domain.ProductQnA.Interfaces;
using Domain.ProductQnA.ValueObjects;
using Domain.Review.Aggregates;
using Domain.Review.Interfaces;
using Domain.Review.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using SharedContracts.FeatureManagement;
using SharedKernel.Exceptions;
using SharedKernel.Models;
using Tests.TestInfrastructure.Builders;
using Tests.TestInfrastructure.Stubs;

namespace Tests.Application.ProductQnA;

public class ProductQnATests : HandlerTestBase
{
    private readonly IProductQuestionRepository _questions = Substitute.For<IProductQuestionRepository>();
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly IReviewRepository _reviews = Substitute.For<IReviewRepository>();
    private readonly IMediaRepository _medias = Substitute.For<IMediaRepository>();
    private readonly IMediaService _mediaService = Substitute.For<IMediaService>();
    private readonly IPurchaseVerificationService _purchases = Substitute.For<IPurchaseVerificationService>();
    private readonly IProductQuestionQueryService _queryService = Substitute.For<IProductQuestionQueryService>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    public ProductQnATests()
    {
        _features.IsEnabledAsync(FeatureFlags.ProductQnA).Returns(true);
    }

    [Fact]
    public void Question_Create_StartsPendingAndRaisesSubmittedEvent()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");

        question.Status.ShouldBe(QuestionStatus.Pending);
        question.DomainEvents.OfType<QuestionSubmittedEvent>().Count().ShouldBe(1);
    }

    [Fact]
    public void Question_Create_EnforcesBodyLength()
    {
        Should.Throw<DomainException>(() =>
            ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "کم"));
        Should.Throw<DomainException>(() =>
            ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), new string('a', 501)));
    }

    [Fact]
    public void Question_Answer_OnPendingQuestion_Throws()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");

        Should.Throw<DomainException>(() =>
            question.Answer(UserId.NewId(), AnswerAuthorKind.Admin, "بله، گارانتی دارد."));
    }

    [Fact]
    public void Question_Moderation_AllowsAnswerAndModeratesAnswer()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        question.Approve(TestClock.UtcNow);

        var answer = question.Answer(UserId.NewId(), AnswerAuthorKind.VerifiedBuyer, "بله، گارانتی دارد.");
        answer.Status.ShouldBe(QuestionStatus.Pending);

        question.ApproveAnswer(answer.Id, TestClock.UtcNow);
        answer.Status.ShouldBe(QuestionStatus.Approved);
        answer.ApprovedAt.ShouldNotBeNull();

        question.RejectAnswer(answer.Id, TestClock.UtcNow);
        answer.Status.ShouldBe(QuestionStatus.Rejected);
    }

    [Fact]
    public void Question_Reject_SetsRejectedStatus()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");

        question.Reject(TestClock.UtcNow);

        question.Status.ShouldBe(QuestionStatus.Rejected);
    }

    [Fact]
    public void Review_AttachMedia_EnforcesCapAndDuplicates()
    {
        var review = new ProductReviewBuilder().Build();
        var ids = Enumerable.Range(0, 5).Select(_ => MediaId.NewId()).ToList();
        foreach (var id in ids)
            review.AttachMedia(id);

        Should.Throw<DomainException>(() => review.AttachMedia(MediaId.NewId()));
        Should.Throw<DomainException>(() => review.AttachMedia(ids[0]!));
    }

    [Fact]
    public void Media_MarkScanStatus_UpdatesStatus()
    {
        var media = new MediaBuilder().WithEntityType("Review").Build();

        media.MarkScanStatus(MediaScanStatus.Infected);

        media.ScanStatus.ShouldBe(MediaScanStatus.Infected);
    }

    [Fact]
    public async Task SubmitQuestion_WhenFlagDisabled_FailsWithoutAdding()
    {
        _features.IsEnabledAsync(FeatureFlags.ProductQnA).Returns(false);
        AuthenticateAs();
        var handler = new SubmitProductQuestionHandler(
            _questions, _products, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new SubmitProductQuestionCommand(Guid.NewGuid(), "متن سوال"), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        await _questions.DidNotReceive().AddAsync(Arg.Any<ProductQuestion>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitQuestion_WhenDailyPendingLimitReached_Fails()
    {
        AuthenticateAs();
        var product = new ProductBuilder().Build();
        _products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _questions.CountPendingByUserSinceAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(5);
        var handler = new SubmitProductQuestionHandler(
            _questions, _products, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new SubmitProductQuestionCommand(product.Id.Value, "متن سوال"), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        await _questions.DidNotReceive().AddAsync(Arg.Any<ProductQuestion>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitQuestion_Success_AddsAndReturnsPendingDto()
    {
        AuthenticateAs();
        var product = new ProductBuilder().Build();
        _products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _questions.CountPendingByUserSinceAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0);
        var handler = new SubmitProductQuestionHandler(
            _questions, _products, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new SubmitProductQuestionCommand(product.Id.Value, "آیا این محصول گارانتی دارد؟"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe("Pending");
        await _questions.Received(1).AddAsync(Arg.Any<ProductQuestion>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswerQuestion_WhenNonBuyer_Forbidden()
    {
        AuthenticateAs();
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        question.Approve(TestClock.UtcNow);
        _questions.GetByIdWithAnswersAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        _purchases.UserHasPurchasedProductAsync(Arg.Any<UserId>(), question.ProductId, Arg.Any<CancellationToken>())
            .Returns(false);
        var handler = new AnswerQuestionHandler(
            _questions, _purchases, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AnswerQuestionCommand(question.Id.Value, "بله، گارانتی دارد."), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task AnswerQuestion_WhenAdmin_SucceedsWithAdminKind()
    {
        AuthenticateAs(isAdmin: true);
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        question.Approve(TestClock.UtcNow);
        _questions.GetByIdWithAnswersAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        var handler = new AnswerQuestionHandler(
            _questions, _purchases, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AnswerQuestionCommand(question.Id.Value, "بله، گارانتی دارد."), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.AuthorKind.ShouldBe(nameof(AnswerAuthorKind.Admin));
        await _purchases.DidNotReceive().UserHasPurchasedProductAsync(
            Arg.Any<UserId>(), Arg.Any<ProductId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswerQuestion_WhenVerifiedBuyer_SucceedsWithVerifiedBuyerKind()
    {
        AuthenticateAs();
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        question.Approve(TestClock.UtcNow);
        _questions.GetByIdWithAnswersAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        _purchases.UserHasPurchasedProductAsync(Arg.Any<UserId>(), question.ProductId, Arg.Any<CancellationToken>())
            .Returns(true);
        var handler = new AnswerQuestionHandler(
            _questions, _purchases, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AnswerQuestionCommand(question.Id.Value, "بله، گارانتی دارد."), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.AuthorKind.ShouldBe(nameof(AnswerAuthorKind.VerifiedBuyer));
    }

    [Fact]
    public async Task ModerateQuestion_InvalidStatus_ReturnsValidation()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        _questions.GetByIdWithAnswersAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        var handler = new ModerateQuestionHandler(_questions, UnitOfWork, DateTimeProvider, _features);

        var result = await handler.Handle(new ModerateQuestionCommand(question.Id.Value, "Unknown"), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task ModerateQuestion_Approve_UpdatesStatus()
    {
        var question = ProductQuestion.Create(ProductId.NewId(), UserId.NewId(), "آیا این محصول گارانتی دارد؟");
        _questions.GetByIdWithAnswersAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        var handler = new ModerateQuestionHandler(_questions, UnitOfWork, DateTimeProvider, _features);

        var result = await handler.Handle(new ModerateQuestionCommand(question.Id.Value, "Approved"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        question.Status.ShouldBe(QuestionStatus.Approved);
    }

    [Fact]
    public async Task AttachMediaToReview_WhenMediaNotClean_Fails()
    {
        var userId = UserId.NewId();
        AuthenticateAs(userId.Value);
        var review = new ProductReviewBuilder().WithUserId(userId).Build();
        var media = new MediaBuilder()
            .WithEntityType("Review")
            .WithEntityId(review.Id.Value)
            .Build();
        media.MarkScanStatus(MediaScanStatus.Infected);
        _reviews.GetByIdWithMediaAsync(review.Id, Arg.Any<CancellationToken>()).Returns(review);
        _medias.GetByIdAsync(media.Id, Arg.Any<CancellationToken>()).Returns(media);
        var handler = new AttachMediaToReviewHandler(
            _reviews, _medias, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AttachMediaToReviewCommand(review.Id.Value, media.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        review.Media.ShouldBeEmpty();
    }

    [Fact]
    public async Task AttachMediaToReview_WhenMediaBelongsToAnotherEntity_Forbidden()
    {
        var userId = UserId.NewId();
        AuthenticateAs(userId.Value);
        var review = new ProductReviewBuilder().WithUserId(userId).Build();
        var media = new MediaBuilder()
            .WithEntityType("Review")
            .WithEntityId(Guid.NewGuid())
            .Build();
        _reviews.GetByIdWithMediaAsync(review.Id, Arg.Any<CancellationToken>()).Returns(review);
        _medias.GetByIdAsync(media.Id, Arg.Any<CancellationToken>()).Returns(media);
        var handler = new AttachMediaToReviewHandler(
            _reviews, _medias, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AttachMediaToReviewCommand(review.Id.Value, media.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task AttachMediaToReview_WhenClean_AttachesMedia()
    {
        var userId = UserId.NewId();
        AuthenticateAs(userId.Value);
        var review = new ProductReviewBuilder().WithUserId(userId).Build();
        var media = new MediaBuilder()
            .WithEntityType("Review")
            .WithEntityId(review.Id.Value)
            .Build();
        _reviews.GetByIdWithMediaAsync(review.Id, Arg.Any<CancellationToken>()).Returns(review);
        _medias.GetByIdAsync(media.Id, Arg.Any<CancellationToken>()).Returns(media);
        var handler = new AttachMediaToReviewHandler(
            _reviews, _medias, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new AttachMediaToReviewCommand(review.Id.Value, media.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        review.Media.Count.ShouldBe(1);
    }

    [Fact]
    public async Task UploadReviewMedia_WhenInvalidContentType_ReturnsValidation()
    {
        AuthenticateAs();
        var handler = new UploadReviewMediaHandler(
            _reviews, _mediaService, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(
            new UploadReviewMediaCommand(Guid.NewGuid(), Stream.Null, "a.gif", "image/gif", 10),
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task UploadReviewMedia_WhenCapReached_Fails()
    {
        var userId = UserId.NewId();
        AuthenticateAs(userId.Value);
        var review = new ProductReviewBuilder().WithUserId(userId).Build();
        for (var i = 0; i < 5; i++)
            review.AttachMedia(MediaId.NewId());
        _reviews.GetByIdWithMediaAsync(review.Id, Arg.Any<CancellationToken>()).Returns(review);
        var handler = new UploadReviewMediaHandler(
            _reviews, _mediaService, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(
            new UploadReviewMediaCommand(review.Id.Value, Stream.Null, "a.jpg", "image/jpeg", 100),
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        await _mediaService.DidNotReceive().UploadAsync(
            Arg.Any<Stream>(), Arg.Any<FilePath>(), Arg.Any<FileSize>(), Arg.Any<string>(),
            Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListProductQuestions_PassesPagingToQueryService()
    {
        var page = new PaginatedResult<ProductQuestionDto>([], 0, 2, 25);
        _queryService.GetApprovedForProductAsync(
            Arg.Any<ProductId>(), 2, 25, Arg.Any<CancellationToken>()).Returns(page);
        var handler = new ListProductQuestionsHandler(_queryService, _features);

        var result = await handler.Handle(
            new ListProductQuestionsQuery(Guid.NewGuid(), 2, 25), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await _queryService.Received(1).GetApprovedForProductAsync(
            Arg.Any<ProductId>(), 2, 25, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QuestionSubmittedEvent_NotifiesAdmins()
    {
        var adminId = Guid.NewGuid();
        _users.ListAdminUserIdsAsync(Arg.Any<CancellationToken>()).Returns([adminId]);
        var handler = new QuestionSubmittedEventHandler(_users, _notifications, _features);

        await handler.Handle(
            new DomainEventNotification<QuestionSubmittedEvent>(
                new QuestionSubmittedEvent(
                    QuestionId.NewId(),
                    ProductId.NewId(),
                    UserId.NewId(),
                    "آیا این محصول گارانتی دارد؟")),
            CancellationToken.None);

        await _notifications.Received(1).CreateNotificationAsync(
            Arg.Is<UserId>(u => u != null && u.Value == adminId),
            "پرسش جدید محصول",
            Arg.Any<string>(),
            NotificationType.SystemAlert.Value,
            "/admin/product-questions",
            Arg.Any<Guid?>(),
            "ProductQuestion",
            Arg.Any<CancellationToken>());
    }
}

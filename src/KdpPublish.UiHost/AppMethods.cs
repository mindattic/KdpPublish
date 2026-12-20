using KdpPublish.Contract;

namespace KdpPublish.UiHost;

/// <summary>The contract's methods (contract.ts in the Electron app); the bodies come with the UiHost task (KP-T98).</summary>
public sealed class AppMethods : IKdpPublishMethods
{
    public Task<KdppublishRunStartResult> RunStartAsync(KdppublishRunStartParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishBooksMarkUnpublishedResult> BooksMarkUnpublishedAsync(KdppublishBooksMarkUnpublishedParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishBooksSignOffResult> BooksSignOffAsync(KdppublishBooksSignOffParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishBooksHoldResult> BooksHoldAsync(KdppublishBooksHoldParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishBooksCoverResult> BooksCoverAsync(KdppublishBooksCoverParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishStoreImportJsonResult> StoreImportJsonAsync(KdppublishStoreImportJsonParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishStoreExportJsonResult> StoreExportJsonAsync(KdppublishStoreExportJsonParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<KdppublishKdpNavigateResult> KdpNavigateAsync(KdppublishKdpNavigateParams parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

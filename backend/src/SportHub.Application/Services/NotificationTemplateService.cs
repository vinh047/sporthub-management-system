using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Notifications;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public sealed class NotificationTemplateService(IUnitOfWork unitOfWork) : INotificationTemplateService
{
    public async Task<IReadOnlyList<NotificationTemplateResponse>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var templates = await unitOfWork.NotificationTemplates.GetOrderedAsync(cancellationToken);
        return templates.Select(Map).ToList();
    }

    public async Task<NotificationTemplateResponse> GetByCodeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        var template = await unitOfWork.NotificationTemplates.GetByCodeAsync(
            NormalizeCode(code),
            cancellationToken)
            ?? throw new NotFoundException("Mẫu thông báo", code);
        return Map(template);
    }

    public async Task<NotificationTemplateResponse> CreateAsync(
        CreateNotificationTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var code = NormalizeCode(request.TemplateCode);
        if (await unitOfWork.NotificationTemplates.GetByCodeAsync(code, cancellationToken) is not null)
            throw new ConflictException($"Mã mẫu thông báo '{code}' đã tồn tại.");

        var template = new NotificationTemplate
        {
            TemplateCode = code,
            TitlePattern = request.TitlePattern.Trim(),
            BodyPattern = request.BodyPattern.Trim()
        };
        await unitOfWork.NotificationTemplates.AddAsync(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(template);
    }

    public async Task<NotificationTemplateResponse> UpdateAsync(
        string code,
        UpdateNotificationTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var template = await unitOfWork.NotificationTemplates.GetByCodeAsync(
            NormalizeCode(code),
            cancellationToken)
            ?? throw new NotFoundException("Mẫu thông báo", code);

        template.TitlePattern = request.TitlePattern.Trim();
        template.BodyPattern = request.BodyPattern.Trim();
        template.UpdatedAt = DateTime.UtcNow;
        unitOfWork.NotificationTemplates.Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(template);
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private static NotificationTemplateResponse Map(NotificationTemplate template)
        => new(template.Id, template.TemplateCode, template.TitlePattern, template.BodyPattern);
}

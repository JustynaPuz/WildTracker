using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class ObservationNoteService : IObservationNoteService
{
    private readonly IObservationNoteRepository _noteRepository;
    private readonly ISightingReportRepository _reportRepository;

    public ObservationNoteService(IObservationNoteRepository noteRepository, ISightingReportRepository reportRepository)
    {
        _noteRepository = noteRepository;
        _reportRepository = reportRepository;
    }

    public async Task<IReadOnlyList<ObservationNoteDto>> GetByReportIdAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        await EnsureReportExistsAsync(reportId, cancellationToken);

        var notes = await _noteRepository.GetByReportIdAsync(reportId, cancellationToken);
        return notes.Select(ObservationNoteMapper.ToDto).ToList();
    }

    public async Task<ObservationNoteDto> GetByIdAsync(Guid reportId, Guid noteId, CancellationToken cancellationToken = default)
    {
        var note = await GetNoteOrThrowAsync(reportId, noteId, cancellationToken);
        return ObservationNoteMapper.ToDto(note);
    }

    public async Task<ObservationNoteDto> CreateAsync(Guid reportId, string content, Guid authorUserId, CancellationToken cancellationToken = default)
    {
        await EnsureReportExistsAsync(reportId, cancellationToken);

        var entity = new ObservationNote(reportId, authorUserId, content);
        await _noteRepository.AddAsync(entity, cancellationToken);
        return ObservationNoteMapper.ToDto(entity);
    }

    public async Task<ObservationNoteDto> UpdateAsync(Guid reportId, Guid noteId, string content, CancellationToken cancellationToken = default)
    {
        var note = await GetNoteOrThrowAsync(reportId, noteId, cancellationToken);

        note.UpdateContent(content);
        await _noteRepository.UpdateAsync(note, cancellationToken);
        return ObservationNoteMapper.ToDto(note);
    }

    public async Task DeleteAsync(Guid reportId, Guid noteId, CancellationToken cancellationToken = default)
    {
        var note = await GetNoteOrThrowAsync(reportId, noteId, cancellationToken);
        await _noteRepository.DeleteAsync(note, cancellationToken);
    }

    private async Task EnsureReportExistsAsync(Guid reportId, CancellationToken cancellationToken)
    {
        _ = await _reportRepository.GetByIdAsync(reportId, cancellationToken)
            ?? throw new NotFoundException($"Sighting report with id '{reportId}' was not found.");
    }

    // a note that belongs to another report is reported as missing, so ids of other reports' notes are not revealed
    private async Task<ObservationNote> GetNoteOrThrowAsync(Guid reportId, Guid noteId, CancellationToken cancellationToken)
    {
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken);

        if (note is null || note.SightingReportId != reportId)
            throw new NotFoundException($"Observation note with id '{noteId}' was not found.");

        return note;
    }
}

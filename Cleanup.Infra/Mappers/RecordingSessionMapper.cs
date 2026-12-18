namespace Cleanup.Infra.Mappers;

[Mapper]
public partial class RecordingSessionMapper : MapperBase
{
    // Only reading is needed: this service never sends a recording back.
    [MapperIgnoreSource(nameof(RecordingSessionDto.Status))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.StartedAt))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.StoppedAt))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.TranscriptPath))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.DiarizationPath))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.Metadata))]
    [MapperIgnoreSource(nameof(RecordingSessionDto.UserId))]
    public partial RecordingSession ToDomain(RecordingSessionDto dto);

    private RecordingId MapRecordingId(string id) => RecordingId.Of(ParseGuid(id));
}
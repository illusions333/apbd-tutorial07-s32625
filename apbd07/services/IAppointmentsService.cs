using apbd07.dtos;

namespace apbd07.services;

public interface IAppointmentsService
{
    Task<IEnumerable<AppointmentListDto>> GetAppointments(string? status, string? patientLastName);
    Task<AppointmentDetailsDto> GetAppointmentById(int idAppointment);
    Task<AppointmentDetailsDto> CreateAppointment(CreateAppointmentRequestDto request);
    Task<AppointmentDetailsDto> UpdateAppointment(int idAppointment, UpdateAppointmentRequestDto request);
    Task DeleteAppointment(int idAppointment);
}
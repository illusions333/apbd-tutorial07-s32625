using apbd07.dtos;
using apbd07.exceptions;
using Microsoft.Data.SqlClient;

namespace apbd07.services;

public class AppointmentsService : IAppointmentsService
{
    private readonly string _connectionString;

    public AppointmentsService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }
    public async Task<IEnumerable<AppointmentListDto>> GetAppointments(string? status, string? patientLastName)
    {
        var sql = """
            SELECT 
                a.IdAppointment,
                a.AppointmentDate,
                a.Status,
                a.Reason,
                p.FirstName + ' ' + p.LastName AS PatientFullName,
                p.Email AS PatientEmail
            FROM Appointments a
            JOIN Patients p ON a.IdPatient = p.IdPatient
            WHERE 1=1
            """;

        var parameters = new List<SqlParameter>();
        
        if (!string.IsNullOrWhiteSpace(status))
        {
            sql += " AND a.Status = @Status";
            parameters.Add(new SqlParameter("@Status", status));
        }

        if (!string.IsNullOrWhiteSpace(patientLastName))
        {
            sql += " AND p.LastName LIKE @LastName";
            parameters.Add(new SqlParameter("@LastName", $"%{patientLastName}%"));
        }

        var result = new List<AppointmentListDto>();

        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters.ToArray());
        
        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            result.Add(new AppointmentListDto
            {
                IdAppointment = reader.GetInt32(reader.GetOrdinal("IdAppointment")),
                AppointmentDate = reader.GetDateTime(reader.GetOrdinal("AppointmentDate")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                Reason = reader.GetString(reader.GetOrdinal("Reason")),
                PatientFullName = reader.GetString(reader.GetOrdinal("PatientFullName")),
                PatientEmail = reader.GetString(reader.GetOrdinal("PatientEmail"))
            });
        }
        
        return result;
    }

    public async Task<AppointmentDetailsDto> GetAppointmentById(int idAppointment)
    {
        var sql = """
                  SELECT
                      a.IdAppointment,
                      a.AppointmentDate,
                      a.Status,
                      a.Reason,
                      a.InternalNotes,
                      a.CreatedAt,
                      p.IdPatient,
                      p.FirstName + ' ' + p.LastName AS PatientFullName,
                      p.Email AS PatientEmail,
                      p.PhoneNumber,
                      p.DateOfBirth,
                      d.FirstName + ' ' + d.LastName AS DoctorFullName,
                      d.LicenseNumber,
                      s.Name AS Specialization
                  FROM Appointments a
                  JOIN Patients p ON a.IdPatient = p.IdPatient
                  JOIN Doctors d ON a.IdDoctor = d.IdDoctor
                  JOIN Specializations s ON d.IdSpecialization = s.IdSpecialization
                  WHERE a.IdAppointment = @IdAppointment
                  """;
        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@IdAppointment", idAppointment);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            throw new NotFoundException($"Appointment with id {idAppointment} was not found.");

        return new AppointmentDetailsDto
        {
            IdAppointment = reader.GetInt32(reader.GetOrdinal("IdAppointment")),
            AppointmentDate = reader.GetDateTime(reader.GetOrdinal("AppointmentDate")),
            Status = reader.GetString(reader.GetOrdinal("Status")),
            Reason = reader.GetString(reader.GetOrdinal("Reason")),
            PatientFullName = reader.GetString(reader.GetOrdinal("PatientFullName")),
            PatientEmail = reader.GetString(reader.GetOrdinal("PatientEmail")),
            PatientPhone = reader.GetString(reader.GetOrdinal("PhoneNumber")),
            PatientDateOfBirth = reader.GetDateTime(reader.GetOrdinal("DateOfBirth")),
            DoctorFullName = reader.GetString(reader.GetOrdinal("DoctorFullName")),
            DoctorLicenseNumber = reader.GetString(reader.GetOrdinal("LicenseNumber")),
            DoctorSpecialization = reader.GetString(reader.GetOrdinal("Specialization"))
        };
    }

    public async Task<AppointmentDetailsDto> CreateAppointment(CreateAppointmentRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new BadRequestException("Reason cannot be empty.");

        if (request.Reason.Length > 250)
            throw new BadRequestException("Reason cannot exceed 250 characters.");

        if (request.AppointmentDate < DateTime.UtcNow)
            throw new BadRequestException("Appointment date cannot be in the past.");
        
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        
        using (var command = new SqlCommand("SELECT IsActive FROM Doctors WHERE IdDoctor = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", request.IdDoctor);
            var result = await command.ExecuteScalarAsync();
            if (result == null)
                throw new NotFoundException($"Doctor with id {request.IdDoctor} was not found.");
            if ((bool) result == false)
                throw new BadRequestException($"Doctor with id {request.IdDoctor} is not active.");
        }
        
        using (var command = new SqlCommand("""
                                        SELECT COUNT(1) FROM Appointments 
                                        WHERE IdDoctor = @IdDoctor 
                                          AND AppointmentDate = @Date 
                                          AND Status = 'Scheduled'
                                        """, connection))
        {
            command.Parameters.AddWithValue("@IdDoctor", request.IdDoctor);
            command.Parameters.AddWithValue("@Date", request.AppointmentDate);
            var count = (int) await command.ExecuteScalarAsync();
            if (count > 0)
                throw new ConflictException("This doctor already has a scheduled appointment at that time.");
        }

        int newId;
        using (var command = new SqlCommand("""
                                        INSERT INTO Appointments (IdPatient, IdDoctor, AppointmentDate, Status, Reason, InternalNotes)
                                        VALUES (@IdPatient, @IdDoctor, @AppointmentDate, 'Scheduled', @Reason, @InternalNotes);
                                        
                                        SELECT SCOPE_IDENTITY();
                                        """, connection))
        {
            command.Parameters.AddWithValue("@IdPatient", request.IdPatient);
            command.Parameters.AddWithValue("@IdDoctor", request.IdDoctor);
            command.Parameters.AddWithValue("@AppointmentDate", request.AppointmentDate);
            command.Parameters.AddWithValue("@Reason", request.Reason);
            command.Parameters.AddWithValue("@InternalNotes", (object?)request.InternalNotes ?? DBNull.Value);
            newId = Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        return await GetAppointmentById(newId);
    }
    
    public async Task<AppointmentDetailsDto> UpdateAppointment(int idAppointment, UpdateAppointmentRequestDto request)
    {
        string[] validStatuses = ["Scheduled", "Completed", "Cancelled"];
        if (!validStatuses.Contains(request.Status))
            throw new BadRequestException($"Invalid status '{request.Status}'. Must be one of: Scheduled, Completed, Cancelled.");
        
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        
        DateTime currentDate;
        string currentStatus;
        using (var command = new SqlCommand(
                   "SELECT Status, AppointmentDate FROM Appointments WHERE IdAppointment = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", idAppointment);
            using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new NotFoundException($"Appointment with id {idAppointment} was not found.");
            currentStatus = reader.GetString(reader.GetOrdinal("Status"));
            currentDate = reader.GetDateTime(reader.GetOrdinal("AppointmentDate"));
        }
        
        using (var command = new SqlCommand(
                   "SELECT IsActive FROM Doctors WHERE IdDoctor = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", request.IdDoctor);
            var result = await command.ExecuteScalarAsync();
            if (result == null)
                throw new NotFoundException($"Doctor with id {request.IdDoctor} was not found.");
            if ((bool) result == false)
                throw new BadRequestException($"Doctor with id {request.IdDoctor} is not active.");
        }
        
        using (var command = new SqlCommand(
                   "SELECT IsActive FROM Patients WHERE IdPatient = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", request.IdPatient);
            var result = await command.ExecuteScalarAsync();
            if (result == null)
                throw new NotFoundException($"Patient with id {request.IdPatient} was not found.");
            if ((bool) result == false)
                throw new BadRequestException($"Patient with id {request.IdPatient} is not active.");
        }
        
        bool dateChanged = (request.AppointmentDate != currentDate);
        
        if (currentStatus == "Completed" && dateChanged)
            throw new BadRequestException("Cannot change the date of a completed appointment.");
        
        if (dateChanged)
        {
            if (request.AppointmentDate < DateTime.UtcNow)
                throw new BadRequestException("Appointment date cannot be in the past.");

            using var command = new SqlCommand("""
                                           SELECT COUNT(1) FROM Appointments
                                           WHERE IdDoctor = @IdDoctor
                                             AND AppointmentDate = @Date
                                             AND Status = 'Scheduled'
                                             AND IdAppointment != @IdAppointment
                                           """, connection);
            command.Parameters.AddWithValue("@IdDoctor", request.IdDoctor);
            command.Parameters.AddWithValue("@Date", request.AppointmentDate);
            command.Parameters.AddWithValue("@IdAppointment", idAppointment);
            var count = (int)await command.ExecuteScalarAsync();
            if (count > 0)
                throw new ConflictException("This doctor already has a scheduled appointment at that time.");
        }

        using (var command = new SqlCommand("""
                                        UPDATE Appointments
                                        SET AppointmentDate = @AppointmentDate,
                                            Status = @Status,
                                            Reason = @Reason,
                                            InternalNotes = @InternalNotes
                                        WHERE IdAppointment = @IdAppointment
                                        """, connection))
        {
            command.Parameters.AddWithValue("@AppointmentDate", request.AppointmentDate);
            command.Parameters.AddWithValue("@Status", request.Status);
            command.Parameters.AddWithValue("@Reason", request.Reason);
            command.Parameters.AddWithValue("@InternalNotes", (object?)request.InternalNotes ?? DBNull.Value);
            command.Parameters.AddWithValue("@IdAppointment", idAppointment);
            await command.ExecuteNonQueryAsync();
        }

        return await GetAppointmentById(idAppointment);
    }
    
    public async Task DeleteAppointment(int idAppointment)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        using (var command = new SqlCommand(
                   "SELECT Status FROM Appointments WHERE IdAppointment = @Id", connection))
        {
            command.Parameters.AddWithValue("@Id", idAppointment);
            var result = await command.ExecuteScalarAsync();
            if (result == null)
                throw new NotFoundException($"Appointment with id {idAppointment} was not found.");
            if ((string)result == "Completed")
                throw new ConflictException("Cannot delete a completed appointment.");
        }

        using var command2 = new SqlCommand(
            "DELETE FROM dbo.Appointments WHERE IdAppointment = @Id", connection);
        command2.Parameters.AddWithValue("@Id", idAppointment);
        await command2.ExecuteNonQueryAsync();
    }
}
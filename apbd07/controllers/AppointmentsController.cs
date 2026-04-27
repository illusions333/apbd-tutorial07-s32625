using apbd07.dtos;
using apbd07.exceptions;
using apbd07.services;
using Microsoft.AspNetCore.Mvc;

namespace apbd07.controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentsController : ControllerBase
{
    private IAppointmentsService _appointmentsService;

    public AppointmentsController(IAppointmentsService appointmentsService)
    {
        _appointmentsService = appointmentsService;
    }
    
    [HttpGet]
    public async Task<IActionResult> GetAppointments([FromQuery] string? status, [FromQuery] string? patientLastName)
    {
        var appointments = await _appointmentsService.GetAppointments(status, patientLastName);
        return Ok(appointments);
    }
    
    [HttpGet("{idAppointment}")]
    public async Task<IActionResult> GetAppointmentById([FromRoute] int idAppointment)
    {
        try
        {
            var appointment = await _appointmentsService.GetAppointmentById(idAppointment);
            return Ok(appointment);
        }
        catch (NotFoundException e)
        {
            return NotFound(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 404
                }
            );
        }
    }
    
    [HttpPost]
    public async Task<IActionResult> CreateAppointment([FromBody] CreateAppointmentRequestDto request)
    {
        try
        {
            var appointment = await _appointmentsService.CreateAppointment(request);
            return CreatedAtAction(nameof(GetAppointmentById), new { idAppointment = appointment.IdAppointment },
                appointment);
        }
        catch (BadRequestException e)
        {
            return BadRequest(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 400
                }
            );
        }
        catch (NotFoundException e)
        {
            return NotFound(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 404
                }
            );
        }
        catch (ConflictException e)
        {
            return Conflict(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 409
                }
            );
        }
    }

    [HttpPut("{idAppointment}")]
    public async Task<IActionResult> UpdateAppointment([FromRoute] int idAppointment, [FromBody] UpdateAppointmentRequestDto request)
    {
        try
        {
            var appointment = await _appointmentsService.UpdateAppointment(idAppointment, request);
            return Ok(appointment);
        } catch (BadRequestException e)
        {
            return BadRequest(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 400
                }
            );
        }
        catch (NotFoundException e)
        {
            return NotFound(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 404
                }
            );
        }
        catch (ConflictException e)
        {
            return Conflict(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 409
                }
            );
        }
    }
    [HttpDelete("{idAppointment}")]
    public async Task<IActionResult> DeleteAppointment([FromRoute] int idAppointment)
    {
        try
        {
            await _appointmentsService.DeleteAppointment(idAppointment);
            return NoContent();
        }
        catch (NotFoundException e)
        {
            return NotFound(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 404
                }
            );
        }
        catch (ConflictException e)
        {
            return Conflict(
                new ErrorResponseDto
                {
                    ErrorMessage = e.Message,
                    ErrorCode = 409
                }
            );
        }
    }
}
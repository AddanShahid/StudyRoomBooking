using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using StudyRoomBooking.Models;
using Microsoft.AspNetCore.Mvc;
using StudyRoomBooking.DAL;
using SubApp2.Api.DTOs;

namespace SubApp2.Api.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingsController : ControllerBase
{
    private readonly IBookingRepository _bookingRepository;
    private readonly IRoomRepository _roomRepository;
    private readonly ILogger<BookingsController> _logger;

    public BookingsController(
        IBookingRepository bookingRepository,
        IRoomRepository roomRepository,
        ILogger<BookingsController> logger)
    {
        _bookingRepository = bookingRepository;
        _roomRepository = roomRepository;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BookingDto>>> GetBookings(
        string? subject,
        DateTime? date,
        int? roomId,
        int? equipmentId)
    {
        var bookings = await _bookingRepository.GetAll();

        if (bookings == null)
        {
            return StatusCode(500, "Could not load bookings.");
        }

        if (!string.IsNullOrWhiteSpace(subject))
            bookings = bookings.Where(b =>
                b.Subject.Contains(subject.Trim(),
                    StringComparison.OrdinalIgnoreCase));

        if (date.HasValue)
            bookings = bookings.Where(b =>
                b.Date.Date == date.Value.Date);

        if (roomId.HasValue)
            bookings = bookings.Where(b =>
                b.RoomId == roomId.Value);

        if (equipmentId.HasValue)
        {
            var rooms = await _roomRepository.GetAll();

            if (rooms == null)
                return StatusCode(500, "Could not load rooms.");

            var matchingIds = rooms
                .Where(r => r.Equipment.Any(e =>
                    e.Id == equipmentId.Value))
                .Select(r => r.Id)
                .ToHashSet();

            bookings = bookings.Where(b =>
                matchingIds.Contains(b.RoomId));
        }

        var bookingDtos = bookings.Select(booking => new BookingDto
        {
            Id = booking.Id,
            StudentName = booking.StudentName,
            RoomId = booking.RoomId,
            Subject = booking.Subject,
            Topic = booking.Topic,
            Date = booking.Date,
            StartTime = booking.StartTime,
            EndTime = booking.EndTime
        }).ToList();

        return Ok(bookingDtos);
    }
    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookingDto>> GetBooking(int id)
    {
        var booking = await _bookingRepository.GetById(id);

        if (booking == null)
        {
            return NotFound($"Booking with ID {id} was not found.");
        }

        var bookingDto = new BookingDto
        {
            Id = booking.Id,
            StudentName = booking.StudentName,
            RoomId = booking.RoomId,
            Subject = booking.Subject,
            Topic = booking.Topic,
            Date = booking.Date,
            StartTime = booking.StartTime,
            EndTime = booking.EndTime
        };

        return Ok(bookingDto);
    }
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<BookingDto>> CreateBooking(CreateBookingDto dto)
    {
        var email = User.FindFirstValue(ClaimTypes.Email);

        if (string.IsNullOrWhiteSpace(email) || email.Length > 60)
            return Forbid();

        var booking = new Booking
        {
            StudentName = email,
            RoomId = dto.RoomId,
            Subject = dto.Subject.Trim(),
            Topic = dto.Topic,
            Date = dto.Date.Date,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime
        };

        var validationResults = new List<ValidationResult>();
        var validationContext = new ValidationContext(booking);

        if (!Validator.TryValidateObject(
            booking, validationContext, validationResults, true))
        {
            return BadRequest(validationResults.Select(r => r.ErrorMessage));
        }

        var room = await _roomRepository.GetById(booking.RoomId);

        if (room == null)
        {
            return BadRequest("The selected room does not exist.");
        }
        
        if (booking.StartTime < room.OpeningTime || booking.EndTime > room.ClosingTime)
        {
            return BadRequest($"{room.Name} is only open from {room.OpeningTime:HH:mm} to {room.ClosingTime:HH:mm}.");
        }

        var overlap = await _bookingRepository.FindOverlap(booking);

        if (overlap != null)
        {
            return Conflict("The room is already booked at this time.");
        }

        var success = await _bookingRepository.Create(booking);

        if (!success)
        {
            return StatusCode(500, "Could not create booking.");
        }

        var bookingDto = new BookingDto
        {
            Id = booking.Id,
            StudentName = booking.StudentName,
            RoomId = booking.RoomId,
            Subject = booking.Subject,
            Topic = booking.Topic,
            Date = booking.Date,
            StartTime = booking.StartTime,
            EndTime = booking.EndTime
        };

        _logger.LogInformation("[BookingsController] {User} opprettet booking {Id}", email, booking.Id);
        return CreatedAtAction(
            nameof(GetBooking),
            new { id = booking.Id },
            bookingDto
        );
    }
    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateBooking(
        int id, CreateBookingDto dto)
    {
        var booking = await _bookingRepository.GetById(id);

        if (booking == null)
        {
            return NotFound($"Booking with ID {id} was not found.");
        }


        if (!User.IsInRole("Admin") &&
                !string.Equals(
                    booking.StudentName,
                    User.FindFirstValue(ClaimTypes.Email),
                    StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("[BookingsController] {User} prøvde å endre booking {Id} som tilhører en annen", User.FindFirstValue(ClaimTypes.Email), id);
            return Forbid();
        }

        booking.RoomId = dto.RoomId;
        booking.Subject = dto.Subject.Trim();
        booking.Topic = dto.Topic;
        booking.Date = dto.Date.Date;
        booking.StartTime = dto.StartTime;
        booking.EndTime = dto.EndTime;

        var validationResults = new List<ValidationResult>();
        var validationContext = new ValidationContext(booking);

        if (!Validator.TryValidateObject(
            booking, validationContext, validationResults, true))
        {
            return BadRequest(validationResults.Select(r => r.ErrorMessage));
        }

        var room = await _roomRepository.GetById(booking.RoomId);

        if (room == null)
        {
            return BadRequest("The selected room does not exist.");
        }

        if (booking.StartTime < room.OpeningTime || booking.EndTime > room.ClosingTime)
        {
            return BadRequest($"{room.Name} is only open from {room.OpeningTime:HH:mm} to {room.ClosingTime:HH:mm}.");
        }

        var overlap = await _bookingRepository.FindOverlap(booking);

        if (overlap != null)
        {
            return Conflict("The room is already booked at this time.");
        }

        var success = await _bookingRepository.Update(booking);

        if (!success)
        {
            return StatusCode(500, "Could not update booking.");
        }

        _logger.LogInformation("[BookingsController] {User} oppdaterte booking {Id}", User.FindFirstValue(ClaimTypes.Email), id);
        return NoContent();
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteBooking(int id)
    {
        var booking = await _bookingRepository.GetById(id);

        if (booking == null)
        {
            return NotFound($"Booking with ID {id} was not found.");
        }

        if (!User.IsInRole("Admin") &&
                !string.Equals(
                    booking.StudentName,
                    User.FindFirstValue(ClaimTypes.Email),
                    StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("[BookingsController] {User} prøvde å slette booking {Id} som tilhører en annen", User.FindFirstValue(ClaimTypes.Email), id);
            return Forbid();
        }
        var success = await _bookingRepository.Delete(id);

        if (!success)
        {
            return StatusCode(500, "Could not delete booking.");
        }

        _logger.LogInformation("[BookingsController] {User} slettet booking {Id}", User.FindFirstValue(ClaimTypes.Email), id);
        return NoContent();
    }

}
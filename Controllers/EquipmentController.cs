using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyRoomBooking.DAL;
using StudyRoomBooking.Models;
using StudyRoomBooking.ViewModels;


namespace StudyRoomBooking.Controllers
{
    // Only admins can create, edit and delete equipment. Everyone can see the list.
    [Authorize(Roles = "Admin")]
    public class EquipmentController : Controller
    {
        private readonly IEquipmentRepository _equipmentRepository;
        private readonly ILogger<EquipmentController> _logger;

        public EquipmentController(IEquipmentRepository equipmentRepository, ILogger<EquipmentController> logger)
        {
            _logger = logger;
            _equipmentRepository = equipmentRepository;
        }

        // Viser alt utstyr
        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            var equipment = await _equipmentRepository.GetAll();
            if (equipment == null)
            {
                _logger.LogError("[EquipmentController] Kunne ikke hente utstyr");
                return Problem("Could not load equipment.");
            }

            var viewModels = equipment.Select(e => new EquipmentViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Description = e.Description
            }).ToList();

            _logger.LogInformation("[EquipmentController] Henter alt utstyr");
            return View(viewModels);
        }

        // Opprette utstyr
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description")] Equipment equipment)
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("[EquipmentController] Ugyldige data ved oppretting av utstyr");
                return View(equipment);
            }

            if (!await _equipmentRepository.Create(equipment))
            {
                ModelState.AddModelError("", "Could not save the equipment.");
                return View(equipment);
            }

            _logger.LogInformation("[EquipmentController] Utstyr {Name} opprettet", equipment.Name);
            return RedirectToAction(nameof(Index));
        }

        // Redigere utstyr
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var equipment = await _equipmentRepository.GetById(id);

            if (equipment == null)
            {
                _logger.LogWarning("[EquipmentController] Fant ikke utstyr {Id}", id);
                return NotFound();
            }

            return View(equipment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description")] Equipment equipment)
        {
            if (id != equipment.Id)
                return NotFound();

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("[EquipmentController] Ugyldige data ved redigering av utstyr {Id}", id);
                return View(equipment);
            }

            if (!await _equipmentRepository.Update(id, equipment))
            {
                ModelState.AddModelError("", "Could not update the equipment.");
                return View(equipment);
            }

            _logger.LogInformation("[EquipmentController] Utstyr {Id} oppdatert", id);
            return RedirectToAction(nameof(Index));
        }

        // Slette utstyr
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var equipment = await _equipmentRepository.GetById(id);

            if (equipment == null)
            {
                _logger.LogWarning("[EquipmentController] Fant ikke utstyr {Id}", id);
                return NotFound();
            }
            return View(equipment);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var equipment = await _equipmentRepository.GetById(id);

            if (equipment == null)
            {
                _logger.LogWarning("[EquipmentController] Fant ikke utstyr {Id} for sletting", id);
                return NotFound();
            }

            if (!await _equipmentRepository.Delete(id))
            {
                return Problem("Could not delete the equipment.");
            }

            _logger.LogInformation("[EquipmentController] Utstyr {Id} slettet", id);
            return RedirectToAction(nameof(Index));
        }
    }
}
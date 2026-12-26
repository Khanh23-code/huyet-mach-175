using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Inventory.DTOs.BloodBags;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace HuyetMach175.Modules.Inventory.Mappings;

public static class BloodBagFilterExtensions
{
    public static IQueryable<BloodBag> ApplyFilter(this IQueryable<BloodBag> query, BloodBagFilterDto filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var statusStr = filter.Status.Trim().ToUpperInvariant();
            if (statusStr == "TESTING")
            {
                query = query.Where(b => b.Status == BagStatus.READY_TESTING);
            }
            else if (Enum.TryParse<BagStatus>(statusStr, true, out var parsedStatus))
            {
                query = query.Where(b => b.Status == parsedStatus);
            }
            else
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Trạng thái túi máu '{filter.Status}' không hợp lệ.");
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.BloodType))
        {
            var btStr = filter.BloodType.Trim().ToUpperInvariant();
            if (!Enum.TryParse<BloodType>(btStr, true, out var parsedBloodType))
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Nhóm máu ABO '{filter.BloodType}' không hợp lệ.");
            }
            query = query.Where(b => b.BloodType == parsedBloodType);
        }

        if (!string.IsNullOrWhiteSpace(filter.RhFactor))
        {
            var rhStr = filter.RhFactor.Trim().ToUpperInvariant();
            if (rhStr is "+" or "POS" or "POSITIVE")
            {
                query = query.Where(b => b.RhFactor == RhFactor.POSITIVE);
            }
            else if (rhStr is "-" or "NEG" or "NEGATIVE")
            {
                query = query.Where(b => b.RhFactor == RhFactor.NEGATIVE);
            }
            else
            {
                throw new HttpException(StatusCodes.Status400BadRequest, $"Yếu tố Rh '{filter.RhFactor}' không hợp lệ.");
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.ComponentType))
        {
            var ctStr = filter.ComponentType.Trim().ToUpperInvariant();
            query = ctStr switch
            {
                "WHOLE_BLOOD" or "WB" => query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == ComponentCode.WB),
                "PACKED_RED_BLOOD_CELLS" or "PRBC" => query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == ComponentCode.PRBC),
                "FRESH_FROZEN_PLASMA" or "FFP" => query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == ComponentCode.FFP),
                "PLATELETS" or "PLT" => query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == ComponentCode.PLT),
                _ => Enum.TryParse<ComponentCode>(ctStr, true, out var parsedCode)
                    ? query.Where(b => b.ComponentType != null && b.ComponentType.TypeCode == parsedCode)
                    : query.Where(b => b.ComponentType != null && EF.Functions.ILike(b.ComponentType.TypeName, $"%{filter.ComponentType.Trim()}%"))
            };
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var kw = filter.Search.Trim();
            query = query.Where(b => EF.Functions.ILike(b.Barcode, $"%{kw}%"));
        }

        if (filter.LocationId.HasValue)
        {
            query = query.Where(b => b.LocationId == filter.LocationId.Value);
        }

        if (filter.RequiresZoneRelocation.HasValue)
        {
            var mustRelocate = filter.RequiresZoneRelocation.Value;
            query = mustRelocate
                ? query.Where(b =>
                    b.Location != null &&
                    !((b.Location.Zone == StorageZone.QUARANTINE &&
                       (b.Status == BagStatus.NEWLY_COLLECTED || b.Status == BagStatus.READY_TESTING || b.Status == BagStatus.TESTED_PASSED)) ||
                      (b.Location.Zone == StorageZone.RELEASED &&
                       (b.Status == BagStatus.AVAILABLE || b.Status == BagStatus.RESERVED)) ||
                      (b.Location.Zone == StorageZone.DISPOSAL_HOLD &&
                       b.Status == BagStatus.LOCKED)))
                : query.Where(b =>
                    b.Location == null ||
                    (b.Location.Zone == StorageZone.QUARANTINE &&
                     (b.Status == BagStatus.NEWLY_COLLECTED || b.Status == BagStatus.READY_TESTING || b.Status == BagStatus.TESTED_PASSED)) ||
                    (b.Location.Zone == StorageZone.RELEASED &&
                     (b.Status == BagStatus.AVAILABLE || b.Status == BagStatus.RESERVED)) ||
                    (b.Location.Zone == StorageZone.DISPOSAL_HOLD &&
                     b.Status == BagStatus.LOCKED));
        }

        if (filter.OnlyTransportDispatched == true)
        {
            query = query.Where(b => b.Session != null && b.Session.TransportHandoverId != null);
        }

        return query;
    }
}
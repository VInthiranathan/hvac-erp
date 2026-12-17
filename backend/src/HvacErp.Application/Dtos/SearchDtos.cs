using HvacErp.Domain.Enums;

namespace HvacErp.Application.Dtos;

/// <summary>One kind of record in a global search: the first matches and whether there are more.</summary>
public record SearchGroupDto<T>(IReadOnlyList<T> Items, bool HasMore);

/// <summary>A client found by name, code, phone, mobile or tax code.</summary>
public record SearchClientHitDto(int Id, string FullName, string Code, string? City, string? Phone);

/// <summary>A quote found by its number (<c>12</c>, <c>12/1</c> or <c>12/1.2</c>).</summary>
public record SearchQuoteHitDto(int Id, int Number, int Version, int Revision, string ClientName, string Status, DateTime CreatedAt);

/// <summary>A repair or revision found by its id or its description.</summary>
public record SearchRepairHitDto(int Id, RepairType Type, string Status, string ClientName, string Description, DateTime InsertedAt);

/// <summary>What the toolbar search found, by kind; each group is empty when the term cannot match it.</summary>
public record GlobalSearchDto(
    SearchGroupDto<SearchClientHitDto> Clients,
    SearchGroupDto<SearchQuoteHitDto> Quotes,
    SearchGroupDto<SearchRepairHitDto> Repairs);

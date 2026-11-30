using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;

namespace FinTransfer.Domain;

public readonly record struct LedgerLeg(Account Account, EntryDirection Direction, decimal Amount);

namespace Parking.Domain.Enums;

/// <summary>3 loại phương tiện trong khuôn viên trường (xe máy điện xếp vào Motorbike).</summary>
public enum VehicleType { Bicycle, Motorbike, ElectricBike }

public enum LotStatus { Operational, Paused, Closed }

public enum EmployeeRole { Attendant, Manager }

public enum CardStatus { Active, Locked, Lost }

public enum SessionStatus { Active, Completed, LostCardCompleted }

public enum ViolationStatus { Unpaid, Resolved }

public enum PaymentStatus { Pending, Completed, Failed }

public enum TransactionType { TopUp, ParkingDebit, Refund }

public enum TopUpChannel { Cash, BankTransfer }

namespace Root.Core.Enums;

/// <summary>Loại công trình chiếm 1 ô xây (building slot) trong bãi trống.</summary>
public enum BuildingType { Sawmill, Workshop, Recruiter, Roost }

/// <summary>Token không chiếm ô xây và không tính vào quyền kiểm soát (Rule).</summary>
public enum TokenType { Wood, Keep }

/// <summary>4 cột của Decree (Sắc lệnh) phe Chim, giải quyết từ trái sang phải.</summary>
public enum DecreeColumn { Recruit, Move, Battle, Build }

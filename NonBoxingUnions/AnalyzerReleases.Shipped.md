## Release 4.1.0

### Removed Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU009  | NonBoxingUnion |  Error   | Invalid Constructor Ref Type
NBU007  | NonBoxingUnion |  Error   | Constructors Must Be Partial
NBU006  | NonBoxingUnion |  Error   | Constructors Must Only Accept 1 Argument
NBU050  | NonBoxingUnion |  Warning | User Defined Ctor Should Only Contain Generic Types

## Release 4.0.0

### New Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU011  | NonBoxingUnion |  Error   | Union Has Invalid Type

### Removed Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU008  | NonBoxingUnion |  Error   | Unions Must Not Be Records

## Release 3.0.0

### New Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU005  | NonBoxingUnion |  Error   | Invalid User Defined Constructor
NBU006  | NonBoxingUnion |  Error   | Constructors Must Only Accept 1 Argument
NBU007  | NonBoxingUnion |  Error   | Constructors Must Be Partial
NBU008  | NonBoxingUnion |  Error   | Unions Must Not Be Records
NBU009  | NonBoxingUnion |  Error   | Invalid Constructor Ref Type
NBU010  | NonBoxingUnion |  Error   | Multiple NonBoxingUnion Attributes Disallowed
NBU050  | NonBoxingUnion |  Warning | Constructors Should Only Contain Generic Types
NBU100  | NonBoxingUnion |  Hidden  | Redundant Attribute Argument Specification

## Release 2.0.0

### New Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU003  | NonBoxingUnion |  Error   | Invalid Union Type Declaration
NBU004  | NonBoxingUnion |  Error   | Invalid Enclosing Type Declaration

## Release 1.1.0

### New Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU002  | NonBoxingUnion |  Error   | Union must declare at least 1 type

## Release 1.0.0

### New Rules

Rule ID |    Category    | Severity |        Notes
--------|----------------|----------|------------------------
NBU001  | NonBoxingUnion |  Error   | Union must not have duplicate types
// Extracto decompilado (iasl) de las tablas ACPI del HP OMEN 15 placa 8EDD.
// Fuente: docs/acpi/tablas-decompiladas/DSDT.dsl

            Device (UBTC)
            {
                Name (_HID, EisaId ("USBC000"))  // _HID: Hardware ID
                Name (_CID, EisaId ("PNP0CA0"))  // _CID: Compatible ID
                Name (_UID, Zero)  // _UID: Unique ID
                Name (_DDN, "USB Type C")  // _DDN: DOS Device Name
                Name (CRS, ResourceTemplate ()
                {
                    Memory32Fixed (ReadWrite,
                        0xFD400BA0,         // Address Base
                        0x00000030,         // Address Length
                        )
                })
                Method (_CRS, 0, NotSerialized)  // _CRS: Current Resource Settings
                {
                    Debug = "UCSI _CRS "
                    Return (CRS) /* \_SB_.UBTC.CRS_ */
                }

                OperationRegion (USBC, SystemMemory, 0xFD400BA0, 0x30)
                Field (USBC, ByteAcc, Lock, Preserve)
                {
                    UVER,   16, 
                    RSV1,   8, 
                    RSV2,   8, 
                    UCCI,   32, 
                    UCMD,   8, 
                    UDLT,   8, 
                    UCSP,   48, 
                    UMGI,   128, 
                    UMGO,   128
                }

                Method (TPLD, 2, Serialized)
                {
                    Name (PCKG, Package (0x01)
                    {
                        Buffer (0x10){}
                    })
                    CreateField (DerefOf (PCKG [Zero]), Zero, 0x07, REV)
                    REV = One
                    CreateField (DerefOf (PCKG [Zero]), 0x40, One, VISI)
                    VISI = Arg0
                    CreateField (DerefOf (PCKG [Zero]), 0x57, 0x08, GPOS)
                    GPOS = Arg1
                    CreateField (DerefOf (PCKG [Zero]), 0x4A, 0x04, SHAP)
                    SHAP = One
                    CreateField (DerefOf (PCKG [Zero]), 0x20, 0x10, WID)
                    WID = 0x08
                    CreateField (DerefOf (PCKG [Zero]), 0x30, 0x10, HGT)
                    HGT = 0x03
                    Return (PCKG) /* \_SB_.UBTC.TPLD.PCKG */
                }

                Device (HSP1)
                {
                    Name (_ADR, Zero)  // _ADR: Address
                    Name (_UPC, Package (0x04)  // _UPC: USB Port Capabilities
                    {
                        0xFF, 
                        0x09, 
                        0x09, 
                        Zero
                    })
                    Method (_PLD, 0, NotSerialized)  // _PLD: Physical Location of Device
                    {
                        Return (TPLD (One, 0x02))
                    }
                }

                Method (_DSM, 4, Serialized)  // _DSM: Device-Specific Method
                {
                    If ((Arg0 == ToUUID ("6f8398c2-7ca4-11e4-ad36-631042b5008f") /* Unknown UUID */))
                    {
                        Switch (ToInteger (Arg2))
                        {
                            Case (Zero)
                            {
                                Debug = "UCSI _DSM fun0 "
                                Return (Buffer (One)
                                {
                                     0x1F                                             // .
                                })
                            }
                            Case (One)
                            {
                                Debug = "UCSI _DSM fun1 "
                                Debug = "Type-C CCI : "
                                Debug = UCCI /* \_SB_.UBTC.UCCI */
                                Debug = "Type-C Control : "
                                Debug = "command : "
                                Debug = UCMD /* \_SB_.UBTC.UCMD */
                                Debug = "data length : "
                                Debug = UDLT /* \_SB_.UBTC.UDLT */
                                Debug = "command data : "
                                Debug = UCSP /* \_SB_.UBTC.UCSP */
                                Debug = "Type-C message out : "
                                Debug = UMGO /* \_SB_.UBTC.UMGO */
                                ^^PC00.LPCB.ITEC.UCIT = One
                            }
                            Case (0x02)
                            {
                                Debug = "UCSI _DSM fun2 "
                                Debug = "Type-C CCI : "
                                Debug = UCCI /* \_SB_.UBTC.UCCI */
                                Debug = "Type-C message in : "
                                Debug = UMGI /* \_SB_.UBTC.UMGI */
                            }
                            Case (0x03)
                            {
                                Debug = "UCSI _DSM fun3 "
                                Return (Zero)
                            }
                            Case (0x04)
                            {
                                Debug = "UCSI _DSM fun4 "
                                Return (Zero)
                            }

                        }
                    }

                    Return (Buffer (One)
                    {
                         0x00                                             // .
                    })
                }
            }

            Method (_Q96, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
            {
                Debug = "_Q96"
                Debug = "Type-C CCI : "
                Debug = ^^^^UBTC.UCCI /* \_SB_.UBTC.UCCI */
                Debug = "Type-C message in : "
                Debug = ^^^^UBTC.UMGI /* \_SB_.UBTC.UMGI */
                Notify (UBTC, 0x80) // Status Change
            }

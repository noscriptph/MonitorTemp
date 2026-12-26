// Extracto decompilado (iasl) de las tablas ACPI del HP OMEN 15 placa 8EDD.
// Fuente: docs/acpi/tablas-decompiladas/DSDT.dsl

            Device (ITEC)
            {
                Name (NGBF, 0xFF)
                Name (NGBT, 0xFF)
                Name (GACP, 0x07)
                Name (ACST, One)
                Name (SMAR, Zero)
                Name (TMAR, Zero)
                Name (NBAP, Zero)
                Name (NNBO, One)
                Name (NDCB, Zero)
                Name (NLB1, 0xC8)
                Name (NLB2, 0x64)
                Name (NBTT, Package (0x08)
                {
                    "Unknown", 
                    "NiMH", 
                    "LiIon"
                })
                Method (UPAD, 0, Serialized)
                {
                    If ((GACP && One))
                    {
                        GACP &= 0x06
                        Local0 = One
                        Local1 = Zero
                        If (ECRG)
                        {
                            Local0 = RPWR /* \_SB_.PC00.LPCB.RPWR */
                            Local1 = ADID /* \_SB_.PC00.LPCB.ADID */
                        }

                        ACST = Local0
                        SMAR = Local1
                    }
                }

                Method (TPAD, 0, Serialized)
                {
                    If ((GACP && One))
                    {
                        GACP &= 0x06
                        Local0 = One
                        Local1 = Zero
                        If (ECRG)
                        {
                            Local0 = PDAD /* \_SB_.PC00.LPCB.PDAD */
                            If ((PDAN && One))
                            {
                                Local1 = 0x07
                            }

                            If ((PDAL && One))
                            {
                                Local1 = One
                            }
                        }

                        ACST = Local0
                        TMAR = Local1
                    }
                }

                Method (GACS, 0, Serialized)
                {
                    UPAD ()
                    Return (ACST) /* \_SB_.PC00.LPCB.ITEC.ACST */
                }

                Method (GPID, 0, Serialized)
                {
                    UPAD ()
                    Return (SMAR) /* \_SB_.PC00.LPCB.ITEC.SMAR */
                }

                Method (TPID, 0, Serialized)
                {
                    TPAD ()
                    Return (TMAR) /* \_SB_.PC00.LPCB.ITEC.TMAR */
                }

                Method (GBAP, 0, Serialized)
                {
                    If ((GACP & 0x02))
                    {
                        GACP &= 0x05
                        If (ECRG)
                        {
                            NBAP = BTAP /* \_SB_.PC00.LPCB.BTAP */
                        }
                    }

                    Return (NBAP) /* \_SB_.PC00.LPCB.ITEC.NBAP */
                }

                Method (PWUP, 2, Serialized)
                {
                    Local0 = Zero
                    Local1 = (Arg0 | GACP) /* \_SB_.PC00.LPCB.ITEC.GACP */
                    GACP = (Local1 & 0x07)
                    If ((GACP & 0x02))
                    {
                        NGBF |= Arg1
                    }

                    If ((GACP & 0x04))
                    {
                        If ((NGBT != 0xFF))
                        {
                            Local0 = One
                        }

                        NGBT |= Arg1
                    }

                    Return (Local0)
                }

                Method (BTDR, 1, Serialized)
                {
                    If ((Arg0 == One))
                    {
                        NNBO = One
                    }
                    ElseIf ((Arg0 == Zero))
                    {
                        NNBO = Zero
                    }

                    Return (NNBO) /* \_SB_.PC00.LPCB.ITEC.NNBO */
                }

                Method (BSTA, 1, Serialized)
                {
                    BTDR (One)
                    Local0 = GBAP ()
                    Local1 = 0x0F
                    If ((Local0 & Arg0))
                    {
                        Local1 = 0x1F
                    }

                    Return (Local1)
                }

                Method (GBSS, 2, Serialized)
                {
                    ToBCD (Arg0, Local0)
                    Local3 = ISTR (Local0, 0x05)
                    Concatenate (Local3, " ", Local4)
                    Local0 = (Arg1 >> 0x05)
                    Local1 = (Local0 & 0x0F)
                    ToBCD (Local1, Local0)
                    Local2 = ISTR (Local0, 0x02)
                    Concatenate (Local4, Local2, Local3)
                    Concatenate (Local3, "/", Local4)
                    Local1 = (Arg1 & 0x1F)
                    ToBCD (Local1, Local0)
                    Local2 = ISTR (Local0, 0x02)
                    Concatenate (Local4, Local2, Local3)
                    Concatenate (Local3, "/", Local4)
                    Local0 = (Arg1 >> 0x09)
                    Local1 = (Local0 + 0x07BC)
                    ToBCD (Local1, Local0)
                    Local2 = ISTR (Local0, 0x04)
                    Concatenate (Local4, Local2, Local3)
                    Return (Local3)
                }

                Method (BTIF, 1, Serialized)
                {
                    Local7 = (One << Arg0)
                    BTDR (One)
                    If ((BSTA (Local7) == 0x0F))
                    {
                        Return (0xFF)
                    }

                    Local0 = NGBF /* \_SB_.PC00.LPCB.ITEC.NGBF */
                    If (((Local0 & Local7) == Zero))
                    {
                        Return (Zero)
                    }

                    BAST [Arg0] = NDBS /* \_SB_.NDBS */
                    NGBT |= Local7
                    If (ECRG)
                    {
                        BSEL = Arg0
                        Switch (Arg0)
                        {
                            Case (Zero)
                            {
                                Local0 = BFC0 /* \_SB_.PC00.LPCB.BFC0 */
                                DerefOf (NBTI [Arg0]) [One] = Local0
                                DerefOf (NBTI [Arg0]) [0x02] = Local0
                                DerefOf (NBTI [Arg0]) [0x04] = BDV0 /* \_SB_.PC00.LPCB.BDV0 */
                            }
                            Case (One)
                            {
                                Local0 = BFC1 /* \_SB_.PC00.LPCB.BFC1 */
                                DerefOf (NBTI [Arg0]) [One] = Local0
                                DerefOf (NBTI [Arg0]) [0x02] = Local0
                            }

                        }

                        Local1 = (Local0 * NLB1) /* \_SB_.PC00.LPCB.ITEC.NLB1 */
                        Divide ((Local1 + 0x63), 0x64, Local3, Local2)
                        DerefOf (NBTI [Arg0]) [0x05] = Local2
                        DerefOf (NBTI [Arg0]) [0x05] = NLB1 /* \_SB_.PC00.LPCB.ITEC.NLB1 */
                        DerefOf (NBTI [Arg0]) [0x06] = NLB2 /* \_SB_.PC00.LPCB.ITEC.NLB2 */
                        Switch (Arg0)
                        {
                            Case (Zero)
                            {
                                Local0 = BSN0 /* \_SB_.PC00.LPCB.BSN0 */
                                Local1 = BMD0 /* \_SB_.PC00.LPCB.BMD0 */
                            }

                        }
                    }

                    Local2 = GBSS (Local0, Local1)
                    DerefOf (NBTI [Arg0]) [0x0A] = Local2
                    NGBF &= ~Local7
                    Return (Zero)
                }

                Method (BTST, 2, Serialized)
                {
                    Local7 = (One << Arg0)
                    BTDR (One)
                    If ((BSTA (Local7) == 0x0F))
                    {
                        BAST [Arg0] = Package (0x04)
                            {
                                Zero, 
                                0xFFFFFFFF, 
                                0xFFFFFFFF, 
                                0xFFFFFFFF
                            }
                        Return (0xFF)
                    }

                    If (Arg1)
                    {
                        NGBT = 0xFF
                    }

                    Local0 = NGBT /* \_SB_.PC00.LPCB.ITEC.NGBT */
                    If (ECRG)
                    {
                        BSEL = Arg0
                        Switch (Arg0)
                        {
                            Case (Zero)
                            {
                                Local0 = BST0 /* \_SB_.PC00.LPCB.BST0 */
                                Local3 = BPR0 /* \_SB_.PC00.LPCB.BPR0 */
                                DerefOf (BAST [Arg0]) [0x02] = BRC0 /* \_SB_.PC00.LPCB.BRC0 */
                                DerefOf (BAST [Arg0]) [0x03] = BPV0 /* \_SB_.PC00.LPCB.BPV0 */
                            }

                        }
                    }

                    DerefOf (BAST [Arg0]) [Zero] = Local0
                    If ((Local0 & One))
                    {
                        Switch (Arg0)
                        {
                            Case (Zero)
                            {
                                Local3 = (0x00010000 - BPR0) /* \_SB_.PC00.LPCB.BPR0 */
                            }
                            Case (One)
                            {
                                Local3 = (0x00010000 - BPR1) /* \_SB_.PC00.LPCB.BPR1 */
                            }

                        }

                        If (((Local3 < 0x64) || (Local3 > 0x1964)))
                        {
                            Local5 = DerefOf (DerefOf (BAST [Arg0]) [One])
                            If (((Local5 < 0x64) || (Local5 > 0x1964)))
                            {
                                Local3 = 0xFFFFFFFF
                            }
                            Else
                            {
                                Local3 = 0xFFFFFFFF
                            }
                        }
                    }

                    If ((^^^^WMID.BRTE == Zero))
                    {
                        Local3 = 0xFFFFFFFF
                    }

                    DerefOf (BAST [Arg0]) [One] = Local3
                    NGBT &= ~Local7
                    Return (Zero)
                }

                Method (ITLB, 0, NotSerialized)
                {
                    If (ECRG)
                    {
                        Local1 = (BFC1 + BFC0) /* \_SB_.PC00.LPCB.BFC0 */
                        Divide ((Local1 + 0x63), 0x64, Local2, Local3)
                        NLB1 = (Local3 * LB1) /* \_SB_.PC00.LPCB.LB1_ */
                        NLB2 = (Local3 * LB2) /* \_SB_.PC00.LPCB.LB2_ */
                    }
                }

                Method (GBTI, 1, NotSerialized)
                {
                    If (ECRG)
                    {
                        If ((BTAP & (One << Arg0)))
                        {
                            BSEL = Arg0
                            Local0 = Package (0x03)
                                {
                                    Zero, 
                                    0x80, 
                                    Buffer (0x80){}
                                }
                            DerefOf (Local0 [0x02]) [Zero] = BDC0 /* \_SB_.PC00.LPCB.BDC0 */
                            DerefOf (Local0 [0x02]) [One] = (BDC0 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x02] = BFC0 /* \_SB_.PC00.LPCB.BFC0 */
                            DerefOf (Local0 [0x02]) [0x03] = (BFC0 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x04] = BRC0 /* \_SB_.PC00.LPCB.BRC0 */
                            DerefOf (Local0 [0x02]) [0x05] = (BRC0 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x08] = BCC0 /* \_SB_.PC00.LPCB.BCC0 */
                            DerefOf (Local0 [0x02]) [0x09] = (BCC0 >> 0x08
                                )
                            Local1 = CBT0 /* \_SB_.PC00.LPCB.CBT0 */
                            Local1 -= 0x0AAC
                            Divide (Local1, 0x0A, Local2, Local3)
                            DerefOf (Local0 [0x02]) [0x0A] = Local3
                            DerefOf (Local0 [0x02]) [0x0B] = (Local3 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x0C] = BPV0 /* \_SB_.PC00.LPCB.BPV0 */
                            DerefOf (Local0 [0x02]) [0x0D] = (BPV0 >> 0x08
                                )
                            Local1 = BPR0 /* \_SB_.PC00.LPCB.BPR0 */
                            DerefOf (Local0 [0x02]) [0x0E] = Local1
                            DerefOf (Local0 [0x02]) [0x0F] = (Local1 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x10] = BDV0 /* \_SB_.PC00.LPCB.BDV0 */
                            DerefOf (Local0 [0x02]) [0x11] = (BDV0 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x12] = BST0 /* \_SB_.PC00.LPCB.BST0 */
                            DerefOf (Local0 [0x02]) [0x13] = (BST0 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x14] = CV01 /* \_SB_.PC00.LPCB.CV01 */
                            DerefOf (Local0 [0x02]) [0x15] = (CV01 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x16] = CV02 /* \_SB_.PC00.LPCB.CV02 */
                            DerefOf (Local0 [0x02]) [0x17] = (CV02 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x18] = CV03 /* \_SB_.PC00.LPCB.CV03 */
                            DerefOf (Local0 [0x02]) [0x19] = (CV03 >> 0x08
                                )
                            DerefOf (Local0 [0x02]) [0x1A] = CV04 /* \_SB_.PC00.LPCB.CV04 */
                            DerefOf (Local0 [0x02]) [0x1B] = (CV04 >> 0x08
                                )
                            CreateField (DerefOf (Local0 [0x02]), 0xE0, 0x80, BTSN)
                            BTSN = GBSS (BSN0, BMD0)
                            Local1 = BMN0 /* \_SB_.PC00.LPCB.BMN0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x0160, (SizeOf (Local1) * 0x08), 
                                BMAN)
                            BMAN = Local1
                            CreateField (DerefOf (Local0 [0x02]), 0x01F0, 0x80, CTN)
                            CTN = BCT0 /* \_SB_.PC00.LPCB.BCT0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x0278, 0x38, BDN)
                            BDN = BDN0 /* \_SB_.PC00.LPCB.BDN0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x02B0, 0x20, BTY)
                            BTY = BTY0 /* \_SB_.PC00.LPCB.BTY0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x02E0, 0x10, BMD)
                            BMD = BMD0 /* \_SB_.PC00.LPCB.BMD0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x02F0, 0x10, CRG)
                            If ((BST0 & One))
                            {
                                CRG = Zero
                            }
                            Else
                            {
                                CRG = CRG0 /* \_SB_.PC00.LPCB.CRG0 */
                            }

                            CreateField (DerefOf (Local0 [0x02]), 0x0300, 0x10, BCV)
                            BCV = BCV0 /* \_SB_.PC00.LPCB.BCV0 */
                            Local1 = BPR0 /* \_SB_.PC00.LPCB.BPR0 */
                            CreateField (DerefOf (Local0 [0x02]), 0x0310, 0x10, CURT)
                            CURT = Local1
                            CreateField (DerefOf (Local0 [0x02]), 0x0350, 0x08, BNUM)
                            BNUM = One
                        }
                    }
                    Else
                    {
                        Local0 = Package (0x02)
                            {
                                0x0D, 
                                Zero
                            }
                    }

                    Return (Local0)
                }

                Name (\NIST, Package (0x10)
                {
                    "0", 
                    "1", 
                    "2", 
                    "3", 
                    "4", 
                    "5", 
                    "6", 
                    "7", 
                    "8", 
                    "9", 
                    "A", 
                    "B", 
                    "C", 
                    "D", 
                    "E", 
                    "F"
                })
                Method (\ISTR, 2, NotSerialized)
                {
                    Local0 = Arg0
                    Local7 = ""
                    Local4 = Arg1
                    While ((Local4 > Zero))
                    {
                        Local1 = (Local0 & 0x0F)
                        Local2 = DerefOf (NIST [Local1])
                        Concatenate (Local2, Local7, Local3)
                        Local7 = Local3
                        Local0 >>= 0x04
                        Local4--
                    }

                    Return (Local7)
                }

                Name (_HID, EisaId ("PNP0C09") /* Embedded Controller Device */)  // _HID: Hardware ID
                Name (_UID, One)  // _UID: Unique ID
                Method (_GPE, 0, NotSerialized)  // _GPE: General Purpose Events
                {
                    If (ESPI)
                    {
                        Local0 = 0x6E
                    }
                    Else
                    {
                        Local0 = 0x17
                    }

                    Return (Local0)
                }

                Method (_CRS, 0, NotSerialized)  // _CRS: Current Resource Settings
                {
                    Name (BFFR, ResourceTemplate ()
                    {
                        IO (Decode16,
                            0x0062,             // Range Minimum
                            0x0062,             // Range Maximum
                            0x00,               // Alignment
                            0x01,               // Length
                            )
                        IO (Decode16,
                            0x0066,             // Range Minimum
                            0x0066,             // Range Maximum
                            0x00,               // Alignment
                            0x01,               // Length
                            )
                    })
                    Return (BFFR) /* \_SB_.PC00.LPCB.ITEC._CRS.BFFR */
                }

                Method (_STA, 0, NotSerialized)  // _STA: Status
                {
                    Return (0x0F)
                }

                Mutex (ECMX, 0x00)
                Name (ECRG, Zero)
                Name (HSWK, Zero)
                Name (PSS1, Zero)
                Name (PSS2, Zero)
                Name (THOT, Zero)
                Name (WAOK, Zero)
                Name (CKAD, One)
                Name (DSTA, Zero)
                Name (XTMP, Zero)
                Name (S5WL, Zero)
                Method (ECRI, 0, Serialized)
                {
                    PWUP (0x07, 0xFF)
                    Local0 = GBAP ()
                    ITLB ()
                }

                Method (NVDD, 0, Serialized)
                {
                    If (CondRefOf (\_SB.PC00.PEG2.PEGP.NDID))
                    {
                        Switch (^^^PEG2.PEGP.NDID)
                        {
                            Case (0x2D98)
                            {
                                NVXX = 0x02
                            }
                            Case (0x2D19)
                            {
                                NVXX = 0x04
                            }
                            Case (0x2D18)
                            {
                                NVXX = 0x06
                            }
                            Default
                            {
                                NVXX = 0x04
                            }

                        }
                    }
                    Else
                    {
                        NVXX = 0x04
                    }
                }

                Method (_REG, 2, NotSerialized)  // _REG: Region Availability
                {
                    AABB (0x80)
                    If (((Arg0 == 0x03) && (Arg1 == One)))
                    {
                        ECRG = Arg1
                        NVDD ()
                        ECRI ()
                        ECON = One
                        If ((LSTE == Zero))
                        {
                            ^^^GFX0.CLID = Zero
                        }

                        If ((LSTE == One))
                        {
                            ^^^GFX0.CLID = 0x03
                        }

                        LIDS = LSTE /* \_SB_.PC00.LPCB.LSTE */
                        PWRS = RPWR /* \_SB_.PC00.LPCB.RPWR */
                        PWUP (0x07, One)
                        GBAP ()
                        _Q0A ()
                        If (CondRefOf (\_SB.IETM))
                        {
                            Notify (IETM, 0xA0) // Device-Specific
                        }

                        If (CondRefOf (\_SB.AC))
                        {
                            Notify (AC, 0x80) // Status Change
                        }

                        If (CondRefOf (\_SB.BAT0))
                        {
                            Notify (BAT0, 0x80) // Status Change
                            Notify (BAT0, 0x81) // Information Change
                        }

                        If (CondRefOf (\_TZ.TZ00))
                        {
                            Notify (\_TZ.TZ00, 0x81) // Information Change
                        }

                        If (CondRefOf (\_TZ.TZ01))
                        {
                            Notify (\_TZ.TZ01, 0x81) // Information Change
                        }

                        If ((OGHP == Zero)){}
                        If ((GPUM == One))
                        {
                            RGPU ()
                        }
                    }
                }

                Method (_Q06, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    PWUP (0x07, One)
                    PWRS = RPWR /* \_SB_.PC00.LPCB.RPWR */
                    Notify (AC, 0x80) // Status Change
                    Notify (BAT0, 0x80) // Status Change
                    ^^^^WMID.GWEV (0x03, Zero)
                }

                Method (_Q08, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    PWUP (0x06, One)
                    Local0 = GBAP ()
                    PWUP (0x04, 0x02)
                    If (BTDR (0x02))
                    {
                        Notify (BAT0, 0x80) // Status Change
                        Notify (BAT0, 0x81) // Information Change
                    }
                }

                Method (_Q09, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    DBST = One
                    PWUP (0x05, One)
                    If (BTDR (0x02))
                    {
                        Notify (BAT0, 0x80) // Status Change
                    }

                    If ((BRC0 == BFC0))
                    {
                        Notify (BAT0, 0x81) // Information Change
                    }

                    If ((BFC0 != LFCC))
                    {
                        Notify (BAT0, 0x81) // Information Change
                    }
                }

                Method (_Q0A, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    LIDS = LSTE /* \_SB_.PC00.LPCB.LSTE */
                    Notify (LID0, 0x80) // Status Change
                }

                Method (_Q0D, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x0D, KBBN)
                }

                Method (_Q13, 0, Serialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Switch (HKNO)
                    {
                        Case (0x04)
                        {
                            Notify (GFX0, 0x80) // Status Change
                        }
                        Case (0x07)
                        {
                            If (CondRefOf (\_SB.PC00.PEG2.PEGP.NDID))
                            {
                                Notify (^^^PEG2.PEGP.LCD0, 0x87) // Device-Specific
                            }

                            BRTN (0x87)
                        }
                        Case (0x08)
                        {
                            If (CondRefOf (\_SB.PC00.PEG2.PEGP.NDID))
                            {
                                Notify (^^^PEG2.PEGP.LCD0, 0x86) // Device-Specific
                            }

                            BRTN (0x86)
                        }
                        Case (0x1D)
                        {
                            ^^^^WMID.GWEV (0x1D, 0x21A7)
                        }

                    }
                }

                Method (_Q1C, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Notify (\_TZ.TZ01, 0x80) // Status Change
                    Notify (\_TZ.TZ01, 0x81) // Information Change
                }

                Method (_Q20, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    P8XH (Zero, 0x20)
                    ^^^^HIDD.HPEM (0x08)
                }

                Method (_Q21, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    P8XH (Zero, 0x21)
                    If (FFAL)
                    {
                        HOTF = One
                        Notify (\_TZ.TZ00, 0x81) // Information Change
                    }
                }

                Method (_Q22, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Notify (\_TZ.TZ00, 0x81) // Information Change
                }

                Method (_Q54, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                }

                Method (_Q66, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Notify (\_TZ.TZ00, 0x80) // Status Change
                    If (CondRefOf (\_SB.IETM))
                    {
                        Notify (IETM, 0xA0) // Device-Specific
                    }
                }

                Method (_Q70, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    SSMP = 0xDC
                }

                Method (_Q71, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    If (BTDR (0x02))
                    {
                        PWUP (0x04, One)
                        Notify (BAT0, 0x81) // Information Change
                    }
                }

                Method (_Q73, 0, Serialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    If ((OGHP == Zero))
                    {
                        DSTA = PROH /* \_SB_.PC00.LPCB.PROH */
                    }
                    ElseIf ((PWRS == Zero))
                    {
                        DSTA = PROH /* \_SB_.PC00.LPCB.PROH */
                    }
                    ElseIf ((ADID == 0x02))
                    {
                        DSTA = PROH /* \_SB_.PC00.LPCB.PROH */
                    }
                    ElseIf ((PDAD == One))
                    {
                        DSTA = PROH /* \_SB_.PC00.LPCB.PROH */
                    }

                    If (CondRefOf (\_SB.PC00.PEG2.PEGP.NDID))
                    {
                        Switch (DSTA)
                        {
                            Case (One)
                            {
                                Notify (^^^PEG2.PEGP, 0xD1) // Hardware-Specific
                            }
                            Case (0x02)
                            {
                                Notify (^^^PEG2.PEGP, 0xD2) // Hardware-Specific
                            }
                            Case (0x03)
                            {
                                Notify (^^^PEG2.PEGP, 0xD3) // Hardware-Specific
                            }
                            Case (0x04)
                            {
                                Notify (^^^PEG2.PEGP, 0xD4) // Hardware-Specific
                            }
                            Case (0x05)
                            {
                                Notify (^^^PEG2.PEGP, 0xD5) // Hardware-Specific
                            }

                        }
                    }
                }

                Method (_Q74, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    HKNO = 0x09
                    ^^^^WMID.GWEV (0x04, 0x0270)
                }

                Method (_Q77, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                }

                Method (_Q79, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x1D, 0x21A5)
                }

                Method (_Q7A, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x1B, 0x07)
                }

                Method (_Q7B, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    HKNO = 0xAB
                    ^^^^WMID.GWEV (0x04, 0x21A4)
                }

                Method (_Q7C, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    HKNO = 0xAC
                    ^^^^WMID.GWEV (0x04, 0x21A9)
                }

                Method (_Q80, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Notify (\_TZ.FAN0, 0x80) // Status Change
                }

                Method (_QB1, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Name (OBUF, Buffer (0x04){})
                    CreateWordField (OBUF, Zero, HKID)
                    CreateByteField (OBUF, 0x02, BLPW)
                    CreateByteField (OBUF, 0x03, BLTO)
                    If ((BLKS == One))
                    {
                        HKID = 0x21AA
                        If ((KBLV == Zero))
                        {
                            BLPW = Zero
                        }
                        ElseIf ((KBLV == One))
                        {
                            BLPW = 0x32
                        }
                        ElseIf ((KBLV == 0x02))
                        {
                            BLPW = 0x64
                        }

                        If ((KBLT == One))
                        {
                            BLTO = 0x03
                        }
                        ElseIf ((KBLT == 0x03))
                        {
                            BLTO = 0x12
                        }
                        ElseIf ((KBLT == Zero))
                        {
                            BLTO = Zero
                        }

                        Local0 = OBUF /* \_SB_.PC00.LPCB.ITEC._QB1.OBUF */
                        ^^^^WMID.GWEV (0x1D, Local0)
                    }
                }

                Method (_QB2, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x1D, 0x21A8)
                }

                Method (_QB3, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x1D, 0x000121A8)
                }

                Method (_Q26, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Name (OBUF, Buffer (0x04){})
                    CreateWordField (OBUF, Zero, HKID)
                    CreateByteField (OBUF, 0x02, FNLS)
                    If ((FNAT == One))
                    {
                        HKID = 0x21AB
                        FNLS = FNLK /* \_SB_.PC00.LPCB.FNLK */
                        Local0 = OBUF /* \_SB_.PC00.LPCB.ITEC._Q26.OBUF */
                        ^^^^WMID.GWEV (0x1D, Local0)
                    }
                }

                Method (_QD5, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    If (((OSYS >= 0x07DF) && ^^^^HIDD.BTLD))
                    {
                        Notify (^^^^HIDD, 0xCE) // Hardware-Specific
                    }
                    Else
                    {
                        Notify (PWRB, 0x80) // Status Change
                    }
                }

                Method (_QD6, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Notify (^^^^HIDD, 0xCF) // Hardware-Specific
                }

                Method (_Q1A, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    Local0 = (KBAM << 0x10)
                    Local0 |= 0x08
                    ^^^^WMID.GWEV (0x1B, Local0)
                }

                Method (_Q1B, 0, NotSerialized)  // _Qxx: EC Query, xx=0x00-0xFF
                {
                    ^^^^WMID.GWEV (0x1B, 0x09)
                }

                Method (BRTB, 0, NotSerialized)
                {
                    Local2 = Buffer (0x0100){}
                    Local2 = ^^^GFX0.BDDC /* External reference */
                    CreateDWordField (Local2, 0x08, MFPC)
                    Name (N220, Package (0x0B)
                    {
                        0x11, 
                        0x1B, 
                        0x25, 
                        0x30, 
                        0x45, 
                        0x60, 
                        0x7A, 
                        0x94, 
                        0xAE, 
                        0xD3, 
                        0xFF
                    })
                    Name (N250, Package (0x0B)
                    {
                        0x0F, 
                        0x19, 
                        0x23, 
                        0x2F, 
                        0x3D, 
                        0x54, 
                        0x6B, 
                        0x83, 
                        0x99, 
                        0xC6, 
                        0xFF
                    })
                    Name (N300, Package (0x0B)
                    {
                        0x0F, 
                        0x19, 
                        0x23, 
                        0x2D, 
                        0x37, 
                        0x50, 
                        0x67, 
                        0x80, 
                        0x9A, 
                        0xC7, 
                        0xFF
                    })
                    Name (N400, Package (0x0B)
                    {
                        0x0E, 
                        0x18, 
                        0x22, 
                        0x2C, 
                        0x40, 
                        0x60, 
                        0x75, 
                        0x8F, 
                        0xAD, 
                        0xD3, 
                        0xFF
                    })
                    Return (N400) /* \_SB_.PC00.LPCB.ITEC.BRTB.N400 */
                }

                Name (BINC, Zero)
                Method (BINI, 0, NotSerialized)
                {
                    Local4 = Buffer (0x28){}
                    Local4 = ^^^GFX0.BCLM /* External reference */
                    CreateByteField (Local4, Zero, BCL0)
                    CreateByteField (Local4, 0x02, BCL1)
                    CreateByteField (Local4, 0x04, BCL2)
                    CreateByteField (Local4, 0x06, BCL3)
                    CreateByteField (Local4, 0x08, BCL4)
                    CreateByteField (Local4, 0x0A, BCL5)
                    CreateByteField (Local4, 0x0C, BCL6)
                    CreateByteField (Local4, 0x0E, BCL7)
                    CreateByteField (Local4, 0x10, BCL8)
                    CreateByteField (Local4, 0x12, BCL9)
                    CreateByteField (Local4, 0x14, BCLA)
                    If ((BINC == Zero))
                    {
                        Local3 = BRTB ()
                        Local1 = Zero
                        Local0 = DerefOf (Local3 [Local1])
                        BCL0 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL1 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL2 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL3 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL4 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL5 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL6 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL7 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL8 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCL9 = Local0
                        ^^^GFX0.BCLP = Local0
                        Local1++
                        Local0 = DerefOf (Local3 [Local1])
                        BCLA = Local0
                        ^^^GFX0.BCLP = Local0
                        BINC = One
                        ^^^GFX0.BCLM = Local4
                    }
                }

                Method (OBCL, 0, NotSerialized)
                {
                    If (((OSYS == 0x03E8) || (OSYS == 0x03E9)))
                    {
                        Return (Package (0x0D)
                        {
                            0x64, 
                            0x3C, 
                            0x06, 
                            0x0A, 
                            0x14, 
                            0x1E, 
                            0x28, 
                            0x32, 
                            0x3C, 
                            0x46, 
                            0x50, 
                            0x5A, 
                            0x64
                        })
                    }
                    ElseIf ((OSYS >= 0x07DC))
                    {
                        Return (Package (0x67)
                        {
                            0x50, 
                            0x32, 
                            Zero, 
                            One, 
                            0x02, 
                            0x03, 
                            0x04, 
                            0x05, 
                            0x06, 
                            0x07, 
                            0x08, 
                            0x09, 
                            0x0A, 
                            0x0B, 
                            0x0C, 
                            0x0D, 
                            0x0E, 
                            0x0F, 
                            0x10, 
                            0x11, 
                            0x12, 
                            0x13, 
                            0x14, 
                            0x15, 
                            0x16, 
                            0x17, 
                            0x18, 
                            0x19, 
                            0x1A, 
                            0x1B, 
                            0x1C, 
                            0x1D, 
                            0x1E, 
                            0x1F, 
                            0x20, 
                            0x21, 
                            0x22, 
                            0x23, 
                            0x24, 
                            0x25, 
                            0x26, 
                            0x27, 
                            0x28, 
                            0x29, 
                            0x2A, 
                            0x2B, 
                            0x2C, 
                            0x2D, 
                            0x2E, 
                            0x2F, 
                            0x30, 
                            0x31, 
                            0x32, 
                            0x33, 
                            0x34, 
                            0x35, 
                            0x36, 
                            0x37, 
                            0x38, 
                            0x39, 
                            0x3A, 
                            0x3B, 
                            0x3C, 
                            0x3D, 
                            0x3E, 
                            0x3F, 
                            0x40, 
                            0x41, 
                            0x42, 
                            0x43, 
                            0x44, 
                            0x45, 
                            0x46, 
                            0x47, 
                            0x48, 
                            0x49, 
                            0x4A, 
                            0x4B, 
                            0x4C, 
                            0x4D, 
                            0x4E, 
                            0x4F, 
                            0x50, 
                            0x51, 
                            0x52, 
                            0x53, 
                            0x54, 
                            0x55, 
                            0x56, 
                            0x57, 
                            0x58, 
                            0x59, 
                            0x5A, 
                            0x5B, 
                            0x5C, 
                            0x5D, 
                            0x5E, 
                            0x5F, 
                            0x60, 
                            0x61, 
                            0x62, 
                            0x63, 
                            0x64
                        })
                    }
                    Else
                    {
                        Return (Package (0x0D)
                        {
                            0x64, 
                            0x3C, 
                            Zero, 
                            0x0A, 
                            0x14, 
                            0x1E, 
                            0x28, 
                            0x32, 
                            0x3C, 
                            0x46, 
                            0x50, 
                            0x5A, 
                            0x64
                        })
                    }
                }
            }

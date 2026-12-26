// Extracto decompilado (iasl) de las tablas ACPI del HP OMEN 15 placa 8EDD.
// Fuente: docs/acpi/tablas-decompiladas/SSD8.dsl

            Method (WMAA, 3, Serialized)
            {
                Acquire (MSMT, 0xFFFF)
                Local0 = WHCM (Arg1, Arg2)
                Release (MSMT)
                Return (Local0)
            }

            Method (WHCM, 2, Serialized)
            {
                CreateDWordField (Arg1, Zero, SNIN)
                CreateDWordField (Arg1, 0x04, COMD)
                CreateDWordField (Arg1, 0x08, CMTP)
                CreateDWordField (Arg1, 0x0C, DASI)
                Switch (Arg0)
                {
                    Case (One)
                    {
                        Local0 = Zero
                    }
                    Case (0x02)
                    {
                        Local0 = 0x04
                    }
                    Case (0x03)
                    {
                        Local0 = 0x80
                    }
                    Case (0x04)
                    {
                        Local0 = 0x0400
                    }
                    Case (0x05)
                    {
                        Local0 = 0x1000
                    }

                }

                Local1 = Buffer ((0x08 + Local0)){}
                CreateDWordField (Local1, Zero, SNOU)
                CreateDWordField (Local1, 0x04, RTCD)
                SNOU = 0x4C494146
                If ((DASI > 0x2000))
                {
                    RTCD = 0x05
                    Return (Local1)
                }

                Local5 = DASI /* \_SB_.WMID.WHCM.DASI */
                CreateField (Arg1, 0x80, (Local5 * 0x08), DAIN)
                RTCD = 0x02
                If ((SNIN == 0x55434553))
                {
                    RTCD = 0x03
                    RTCC = Zero
                    Switch (COMD)
                    {
                        Case (One)
                        {
                            If (((CMTP > Zero) && (CMTP <= 0xFF)))
                            {
                                If ((DASI < DerefOf (RCDS [(CMTP - One)])))
                                {
                                    RTCD = 0x05
                                }
                                Else
                                {
                                    Local2 = RDCF (CMTP, Arg1)
                                    RTCD = RTCC /* \_SB_.WMID.RTCC */
                                }
                            }
                        }
                        Case (0x02)
                        {
                            If (((CMTP > Zero) && (CMTP <= 0xFF)))
                            {
                                If ((DASI < DerefOf (WCDS [(CMTP - One)])))
                                {
                                    RTCD = 0x05
                                }
                                Else
                                {
                                    Local2 = WRCF (CMTP, Arg1)
                                    RTCD = RTCC /* \_SB_.WMID.RTCC */
                                }
                            }
                        }
                        Case (0x00020008)
                        {
                            Local2 = GMCF (CMTP, DAIN)
                            RTCD = RTCC /* \_SB_.WMID.RTCC */
                        }
                        Case (0x00020009)
                        {
                            Local2 = LDCF (CMTP, DAIN)
                            RTCD = RTCC /* \_SB_.WMID.RTCC */
                        }
                        Case (0x0002000B)
                        {
                            Switch (CMTP)
                            {
                                Case (Zero)
                                {
                                    Local2 = TC00 ()
                                    RTCD = Zero
                                }
                                Case (One)
                                {
                                    Local2 = TC01 (Arg1)
                                    RTCD = Zero
                                }

                            }
                        }

                    }
                }

                If ((RTCD == Zero))
                {
                    RTCD = DerefOf (Local2 [Zero])
                    If ((RTCD == Zero))
                    {
                        If ((DerefOf (Local2 [One]) <= Local0))
                        {
                            Local0 = Zero
                            While ((Local0 < DerefOf (Local2 [One])))
                            {
                                Local1 [(Local0 + 0x08)] = DerefOf (DerefOf (
                                    Local2 [0x02]) [Local0])
                                Local0++
                            }

                            SNOU = 0x53534150
                        }
                        Else
                        {
                            RTCD = 0x05
                        }
                    }
                }

                Return (Local1)
            }

            Method (RDCF, 2, Serialized)
            {
                Switch (Arg0)
                {
                    Case (0x07)
                    {
                        RTCC = Zero
                        Return (GBTI (Arg1))
                    }
                    Case (0x0F)
                    {
                        RTCC = Zero
                        Return (GSAS ())
                    }
                    Case (0x10)
                    {
                        RTCC = Zero
                        Return (GWSD ())
                    }
                    Case (0x1D)
                    {
                        RTCC = Zero
                        Return (GDLC ())
                    }
                    Case (0x08)
                    {
                        RTCC = Zero
                        Return (GBBH ())
                    }
                    Case (0x09)
                    {
                        RTCC = Zero
                        Return (GKHS ())
                    }
                    Case (0x0A)
                    {
                        RTCC = Zero
                        Return (GKHF ())
                    }
                    Case (0x0C)
                    {
                        RTCC = Zero
                        Return (GKLB ())
                    }
                    Case (0x0D)
                    {
                        RTCC = Zero
                        Return (GFRT ())
                    }
                    Case (0x1E)
                    {
                        RTCC = Zero
                        Return (GBUS ())
                    }
                    Case (0x28)
                    {
                        RTCC = Zero
                        Return (GTDC (Arg1))
                    }
                    Case (0x29)
                    {
                        RTCC = Zero
                        Return (GFCC ())
                    }
                    Case (0x2A)
                    {
                        RTCC = Zero
                        Return (GPES ())
                    }
                    Case (0x2B)
                    {
                        RTCC = Zero
                        Return (GBCC ())
                    }
                    Case (0x2C)
                    {
                        RTCC = Zero
                        Return (GTCS ())
                    }
                    Case (0x35)
                    {
                        RTCC = Zero
                        Return (GJVS ())
                    }
                    Case (0x36)
                    {
                        RTCC = Zero
                        Return (GPST ())
                    }
                    Case (0x37)
                    {
                        RTCC = Zero
                        Return (GBCT ())
                    }
                    Case (0x38)
                    {
                        RTCC = Zero
                        Return (GBST ())
                    }
                    Case (0x3E)
                    {
                        RTCC = Zero
                        Return (GPPS ())
                    }
                    Case (0x44)
                    {
                        RTCC = Zero
                        Return (GBMF ())
                    }
                    Case (0x4B)
                    {
                        RTCC = Zero
                        Return (GBCI ())
                    }
                    Case (0x4C)
                    {
                        RTCC = Zero
                        Return (GTPS ())
                    }
                    Case (0x4D)
                    {
                        RTCC = Zero
                        Return (GPCS ())
                    }
                    Case (0x52)
                    {
                        RTCC = Zero
                        Return (GGPM ())
                    }
                    Case (0x53)
                    {
                        RTCC = Zero
                        Return (GEEP (Arg1))
                    }
                    Case (0x56)
                    {
                        RTCC = Zero
                        Return (GABO ())
                    }
                    Case (0x58)
                    {
                        RTCC = Zero
                        Return (GICS ())
                    }
                    Case (0x5C)
                    {
                        RTCC = Zero
                        Return (GDHD (Arg1))
                    }
                    Default
                    {
                        Local0 = Package (0x03)
                            {
                                Zero, 
                                0x04, 
                                Buffer (0x04)
                                {
                                     0x00, 0x00, 0x00, 0x00                           // ....
                                }
                            }
                        RTCC = 0x04
                        Return (Local0)
                    }

                }
            }

            Method (WRCF, 2, Serialized)
            {
                CreateDWordField (Arg1, 0x10, DDWD)
                Switch (Arg0)
                {
                    Case (0x09)
                    {
                        RTCC = Zero
                        Return (SHKS (Arg1))
                    }
                    Case (0x0A)
                    {
                        RTCC = Zero
                        Return (SHKF (Arg1))
                    }
                    Case (0x10)
                    {
                        RTCC = Zero
                        Return (SWSD (Arg1))
                    }
                    Case (0x1D)
                    {
                        RTCC = Zero
                        Return (SDLC (Arg1))
                    }
                    Case (0x1E)
                    {
                        RTCC = Zero
                        Return (SBUS (Arg1))
                    }
                    Case (0x28)
                    {
                        RTCC = Zero
                        Return (STDC (DDWD))
                    }
                    Case (0x29)
                    {
                        RTCC = Zero
                        Return (SFCC (Arg1))
                    }
                    Case (0x2A)
                    {
                        RTCC = Zero
                        Return (SPES (Arg1))
                    }
                    Case (0x2B)
                    {
                        RTCC = Zero
                        Return (SBCC (DDWD))
                    }
                    Case (0x2C)
                    {
                        RTCC = Zero
                        Return (STCS (DDWD))
                    }
                    Case (0x34)
                    {
                        RTCC = Zero
                        Return (SBKT (Arg1))
                    }
                    Case (0x35)
                    {
                        RTCC = Zero
                        Return (SJVS (Arg1))
                    }
                    Case (0x36)
                    {
                        RTCC = Zero
                        Return (SPST (Arg1))
                    }
                    Case (0x37)
                    {
                        RTCC = Zero
                        Return (SBCT (Arg1))
                    }
                    Case (0x38)
                    {
                        RTCC = Zero
                        Return (SBST (Arg1))
                    }
                    Case (0x3E)
                    {
                        RTCC = Zero
                        Return (SPPS (Arg1))
                    }
                    Case (0x3F)
                    {
                        RTCC = Zero
                        Return (SPMB (Arg1))
                    }
                    Case (0x4C)
                    {
                        RTCC = Zero
                        Return (STPS (Arg1))
                    }
                    Case (0x52)
                    {
                        RTCC = Zero
                        Return (SGPM (Arg1))
                    }
                    Case (0x53)
                    {
                        RTCC = Zero
                        Return (SEEP (Arg1))
                    }
                    Case (0x58)
                    {
                        RTCC = Zero
                        Return (SICS (Arg1))
                    }
                    Case (0x5C)
                    {
                        RTCC = Zero
                        Return (SDHD (Arg1))
                    }
                    Default
                    {
                        Local0 = Package (0x03)
                            {
                                Zero, 
                                0x04, 
                                Buffer (0x04)
                                {
                                     0x00, 0x00, 0x00, 0x00                           // ....
                                }
                            }
                        RTCC = 0x04
                        Return (Local0)
                    }

                }
            }

            Method (GMCF, 2, Serialized)
            {
                Switch (Arg0)
                {
                    Case (One)
                    {
                        RTCC = Zero
                        Return (GC01 ())
                    }
                    Case (0x02)
                    {
                        RTCC = Zero
                        Return (GC02 ())
                    }
                    Case (0x03)
                    {
                        RTCC = Zero
                        Return (GC03 (Arg1))
                    }
                    Case (0x04)
                    {
                        RTCC = Zero
                        Return (GC04 (Arg1))
                    }
                    Case (0x05)
                    {
                        RTCC = Zero
                        Return (GC05 (Arg1))
                    }
                    Case (0x06)
                    {
                        RTCC = Zero
                        Return (GC06 ())
                    }
                    Case (0x07)
                    {
                        RTCC = Zero
                        Return (GC07 (Arg1))
                    }
                    Case (0x08)
                    {
                        RTCC = Zero
                        Return (GC08 ())
                    }
                    Case (0x09)
                    {
                        RTCC = Zero
                        Return (GC09 (Arg1))
                    }
                    Case (0x0A)
                    {
                        RTCC = Zero
                        Return (GC0A ())
                    }
                    Case (0x0B)
                    {
                        RTCC = Zero
                        Return (GC0B (Arg1))
                    }
                    Case (0x0C)
                    {
                        RTCC = Zero
                        Return (GC0C ())
                    }
                    Case (0x0D)
                    {
                        RTCC = Zero
                        Return (GC0D (Arg1))
                    }
                    Case (0x0E)
                    {
                        RTCC = Zero
                        Return (GC0E (Arg1))
                    }
                    Case (0x0F)
                    {
                        RTCC = Zero
                        Return (GC0F (Arg1))
                    }
                    Case (0x10)
                    {
                        RTCC = Zero
                        Return (GC10 ())
                    }
                    Case (0x11)
                    {
                        RTCC = Zero
                        Return (GC11 (Arg1))
                    }
                    Case (0x12)
                    {
                        RTCC = Zero
                        Return (GC12 (Arg1))
                    }
                    Case (0x13)
                    {
                        RTCC = Zero
                        Return (GC13 ())
                    }
                    Case (0x14)
                    {
                        RTCC = Zero
                        Return (GC14 (Arg1))
                    }
                    Case (0x15)
                    {
                        RTCC = Zero
                        Return (GC15 (Arg1))
                    }
                    Case (0x16)
                    {
                        RTCC = Zero
                        Return (GC16 (Arg1))
                    }
                    Case (0x17)
                    {
                        RTCC = Zero
                        Return (GC17 (Arg1))
                    }
                    Case (0x18)
                    {
                        RTCC = Zero
                        Return (GC18 ())
                    }
                    Case (0x19)
                    {
                        RTCC = Zero
                        Return (GC19 (Arg1))
                    }
                    Case (0x1A)
                    {
                        RTCC = Zero
                        Return (GC1A (Arg1))
                    }
                    Case (0x1B)
                    {
                        RTCC = Zero
                        Return (GC1B ())
                    }
                    Case (0x1C)
                    {
                        RTCC = Zero
                        Return (GC1C (Arg1))
                    }
                    Case (0x1D)
                    {
                        RTCC = Zero
                        Return (GC1D ())
                    }
                    Case (0x1E)
                    {
                        RTCC = Zero
                        Return (GC1E (Arg1))
                    }
                    Case (0x1F)
                    {
                        RTCC = Zero
                        Return (GC1F ())
                    }
                    Case (0x20)
                    {
                        RTCC = Zero
                        Return (GC20 (Arg1))
                    }
                    Case (0x21)
                    {
                        RTCC = Zero
                        Return (GC21 ())
                    }
                    Case (0x22)
                    {
                        RTCC = Zero
                        Return (GC22 (Arg1))
                    }
                    Case (0x23)
                    {
                        RTCC = Zero
                        Return (GC23 (Arg1))
                    }
                    Case (0x24)
                    {
                        RTCC = Zero
                        Return (GC24 ())
                    }
                    Case (0x25)
                    {
                        RTCC = Zero
                        Return (GC25 (Arg1))
                    }
                    Case (0x26)
                    {
                        RTCC = Zero
                        Return (GC26 ())
                    }
                    Case (0x27)
                    {
                        RTCC = Zero
                        Return (GC27 (Arg1))
                    }
                    Case (0x28)
                    {
                        RTCC = Zero
                        Return (GC28 ())
                    }
                    Case (0x29)
                    {
                        RTCC = Zero
                        Return (GC29 (Arg1))
                    }
                    Case (0x2A)
                    {
                        RTCC = Zero
                        Return (GC2A ())
                    }
                    Case (0x2B)
                    {
                        RTCC = Zero
                        Return (GC2B ())
                    }
                    Case (0x2C)
                    {
                        RTCC = Zero
                        Return (GC2C ())
                    }
                    Case (0x2D)
                    {
                        RTCC = Zero
                        Return (GC2D ())
                    }
                    Case (0x2E)
                    {
                        RTCC = Zero
                        Return (GC2E (Arg1))
                    }
                    Case (0x2F)
                    {
                        RTCC = Zero
                        Return (GC2F ())
                    }
                    Case (0x30)
                    {
                        RTCC = Zero
                        Return (GC30 ())
                    }
                    Case (0x31)
                    {
                        RTCC = Zero
                        Return (GC31 (Arg1))
                    }
                    Case (0x32)
                    {
                        RTCC = Zero
                        Return (GC32 (Arg1))
                    }
                    Case (0x33)
                    {
                        RTCC = Zero
                        Return (GC33 ())
                    }
                    Case (0x34)
                    {
                        RTCC = Zero
                        Return (GC34 (Arg1))
                    }
                    Case (0x35)
                    {
                        \_SB.AABB (0x35)
                        RTCC = Zero
                        Return (GC35 (Arg1))
                    }
                    Case (0x36)
                    {
                        RTCC = Zero
                        Return (GC36 (Arg1))
                    }
                    Case (0x37)
                    {
                        RTCC = Zero
                        Return (GC37 (Arg1))
                    }
                    Default
                    {
                        Local0 = Package (0x03)
                            {
                                Zero, 
                                0x04, 
                                Buffer (0x04)
                                {
                                     0x00, 0x00, 0x00, 0x00                           // ....
                                }
                            }
                        RTCC = 0x04
                        Return (Local0)
                    }

                }
            }

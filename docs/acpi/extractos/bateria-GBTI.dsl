// Extracto decompilado (iasl) de las tablas ACPI del HP OMEN 15 placa 8EDD.
// Fuente: docs/acpi/tablas-decompiladas/SSD8.dsl

            Method (GBTI, 1, NotSerialized)
            {
                Local3 = DerefOf (Arg0 [0x10])
                If ((Local3 < SizeOf (NBTI)))
                {
                    If ((Local3 == Zero))
                    {
                        If (((\_SB.PC00.LPCB.BTAP & One) == One))
                        {
                            RTCC = Zero
                            Return (\_SB.PC00.LPCB.ITEC.GBTI (Local3))
                        }
                        Else
                        {
                            RTCC = 0x34
                            Return (\_SB.PC00.LPCB.ITEC.GBTI (Local3))
                        }
                    }
                    ElseIf ((Local3 == One))
                    {
                        If (((\_SB.PC00.LPCB.BTAP & 0x02) == 0x02))
                        {
                            RTCC = Zero
                            Return (\_SB.PC00.LPCB.ITEC.GBTI (Local3))
                        }
                        Else
                        {
                            RTCC = 0x34
                            Return (\_SB.PC00.LPCB.ITEC.GBTI (Local3))
                        }
                    }
                    Else
                    {
                        RTCC = 0x34
                        Return (\_SB.PC00.LPCB.ITEC.GBTI (Local3))
                    }
                }
                ElseIf ((\_SB.PC00.LPCB.BDNC == One))
                {
                    Local0 = Package (0x03)
                        {
                            0x37, 
                            0x80, 
                            Buffer (0x80){}
                        }
                    Return (Local0)
                }
                Else
                {
                    Return (Package (0x02)
                    {
                        0x04, 
                        Zero
                    })
                }
            }

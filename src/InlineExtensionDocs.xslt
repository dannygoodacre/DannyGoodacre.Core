<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
    <xsl:output method="xml" indent="no" encoding="utf-8"/>

    <xsl:key name="member" match="member" use="@name"/>

    <xsl:template match="@* | node()">
        <xsl:copy>
            <xsl:apply-templates select="@* | node()"/>
        </xsl:copy>
    </xsl:template>

    <xsl:template match="member[inheritdoc[contains(@cref, '&lt;G&gt;$') and key('member', @cref)]]">
        <xsl:copy>
            <xsl:copy-of select="@*"/>
            <xsl:copy-of select="key('member', inheritdoc/@cref)/node()"/>
            <xsl:apply-templates select="*[not(self::inheritdoc)]"/>
        </xsl:copy>
    </xsl:template>
</xsl:stylesheet>
